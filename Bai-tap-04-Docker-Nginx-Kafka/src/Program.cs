using EduHub.MiniApi.Messaging;
using Microsoft.AspNetCore.HttpOverrides;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:Default");
builder.Services.AddNpgsqlDataSource(connectionString);
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<IRegistrationEventPublisher, KafkaRegistrationEventPublisher>();

builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();

app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Instance"] = Environment.MachineName;
    await next();
});

app.MapGet("/health", () => Results.Ok(new { status = "Healthy" }));

var api = app.MapGroup("/api/v1");

api.MapGet("/whoami", (HttpContext ctx) => Results.Ok(new
{
    instance = Environment.MachineName,
    remoteIp = ctx.Connection.RemoteIpAddress?.ToString(),
    scheme = ctx.Request.Scheme,
}));

// GET /api/v1/courses/{courseId}/registrations  ->  200 | 404
api.MapGet("/courses/{courseId:int}/registrations", async (int courseId, NpgsqlDataSource db) =>
{
    await using var conn = await db.OpenConnectionAsync();

    if (!await CourseExists(conn, courseId))
        return NotFound($"Course {courseId} does not exist.");

    await using var cmd = new NpgsqlCommand("""
        SELECT r.id, r.member_id, m.full_name, r.course_id, r.status
        FROM registrations r
        JOIN members m ON m.id = r.member_id
        WHERE r.course_id = @courseId
        ORDER BY r.id
        """, conn);
    cmd.Parameters.AddWithValue("courseId", courseId);

    var list = new List<RegistrationDto>();
    await using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync())
        list.Add(new RegistrationDto(reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2),
                                     reader.GetInt32(3), reader.GetString(4)));
    return Results.Ok(list);
});

// POST /api/v1/courses/{courseId}/registrations  ->  201 | 400 | 404 | 409
api.MapPost("/courses/{courseId:int}/registrations", async (int courseId, CreateRegistrationRequest body,
    NpgsqlDataSource db, IRegistrationEventPublisher publisher, ILogger<Program> log) =>
{
    if (body.MemberId <= 0)
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["memberId"] = ["memberId must be a positive integer."],
        });

    await using var conn = await db.OpenConnectionAsync();

    if (!await CourseExists(conn, courseId))
        return NotFound($"Course {courseId} does not exist.");
    if (!await MemberExists(conn, body.MemberId))
        return NotFound($"Member {body.MemberId} does not exist.");

    await using (var full = new NpgsqlCommand("""
        SELECT COUNT(r.id) >= c.capacity
        FROM courses c
        LEFT JOIN registrations r ON r.course_id = c.id AND r.status <> 'cancelled'
        WHERE c.id = @courseId
        GROUP BY c.id
        """, conn))
    {
        full.Parameters.AddWithValue("courseId", courseId);
        if ((bool)(await full.ExecuteScalarAsync())!)
            return Conflict("Course is full", $"Course {courseId} has no seats left.");
    }

    CreatedRegistrationDto created;
    string memberEmail, courseTitle;
    try
    {
        await using var insert = new NpgsqlCommand("""
            WITH ins AS (
              INSERT INTO registrations (member_id, course_id)
              VALUES (@memberId, @courseId)
              RETURNING id, status, member_id, course_id
            )
            SELECT ins.id, ins.status, m.email, c.title
            FROM ins
            JOIN members m ON m.id = ins.member_id
            JOIN courses c ON c.id = ins.course_id
            """, conn);
        insert.Parameters.AddWithValue("memberId", body.MemberId);
        insert.Parameters.AddWithValue("courseId", courseId);

        await using var reader = await insert.ExecuteReaderAsync();
        await reader.ReadAsync();
        created = new CreatedRegistrationDto(reader.GetInt32(0), body.MemberId, courseId, reader.GetString(1));
        memberEmail = reader.GetString(2);
        courseTitle = reader.GetString(3);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        return Conflict("Duplicate registration",
            $"Member {body.MemberId} has already registered for course {courseId}.");
    }

    try
    {
        await publisher.PublishAsync(new RegistrationCreated(
            created.Id, created.MemberId, memberEmail, courseId, courseTitle, DateTimeOffset.UtcNow));
    }
    catch (Exception ex)
    {
        log.LogError(ex, "Could not publish registration-created for registration {RegistrationId}", created.Id);
    }

    return Results.Created($"/api/v1/registrations/{created.Id}", created);
});

// PATCH /api/v1/registrations/{id}  body {"status":"confirmed"|"cancelled"}  ->  200 | 400 | 404 | 409
api.MapPatch("/registrations/{id:int}", async (int id, UpdateStatusRequest body, NpgsqlDataSource db) =>
{
    if (body.Status is not ("confirmed" or "cancelled"))
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["status"] = ["status must be 'confirmed' or 'cancelled'."],
        });

    await using var conn = await db.OpenConnectionAsync();

    await using var get = new NpgsqlCommand(
        "SELECT member_id, course_id, status FROM registrations WHERE id = @id", conn);
    get.Parameters.AddWithValue("id", id);
    int memberId, courseId;
    string current;
    await using (var reader = await get.ExecuteReaderAsync())
    {
        if (!await reader.ReadAsync())
            return NotFound($"Registration {id} does not exist.");
        memberId = reader.GetInt32(0);
        courseId = reader.GetInt32(1);
        current = reader.GetString(2);
    }

    if (current == "cancelled")
        return Conflict("Registration already cancelled", $"Registration {id} is cancelled and cannot change.");

    await using var update = new NpgsqlCommand("UPDATE registrations SET status = @status WHERE id = @id", conn);
    update.Parameters.AddWithValue("status", body.Status);
    update.Parameters.AddWithValue("id", id);
    await update.ExecuteNonQueryAsync();

    return Results.Ok(new CreatedRegistrationDto(id, memberId, courseId, body.Status));
});

app.Run();

static Task<bool> CourseExists(NpgsqlConnection conn, int id) =>
    ExistsAsync(conn, "SELECT EXISTS (SELECT 1 FROM courses WHERE id = @id)", id);

static Task<bool> MemberExists(NpgsqlConnection conn, int id) =>
    ExistsAsync(conn, "SELECT EXISTS (SELECT 1 FROM members WHERE id = @id)", id);

static async Task<bool> ExistsAsync(NpgsqlConnection conn, string sql, int id)
{
    await using var cmd = new NpgsqlCommand(sql, conn);
    cmd.Parameters.AddWithValue("id", id);
    return (bool)(await cmd.ExecuteScalarAsync())!;
}

static IResult NotFound(string detail) =>
    Results.Problem(title: "Not Found", detail: detail, statusCode: StatusCodes.Status404NotFound,
        type: "https://tools.ietf.org/html/rfc9110#section-15.5.5");

static IResult Conflict(string title, string detail) =>
    Results.Problem(title: title, detail: detail, statusCode: StatusCodes.Status409Conflict,
        type: "https://tools.ietf.org/html/rfc9110#section-15.5.10");

public record CreateRegistrationRequest(int MemberId);
public record UpdateStatusRequest(string? Status);
public record CreatedRegistrationDto(int Id, int MemberId, int CourseId, string Status);
public record RegistrationDto(int Id, int MemberId, string MemberName, int CourseId, string Status);
