using Npgsql;

var builder = WebApplication.CreateBuilder(args);

// Hỗ trợ trả lỗi theo định dạng chuẩn Problem Details (RFC 9457)
builder.Services.AddProblemDetails();

var app = builder.Build();
app.UseExceptionHandler();

// Đọc chuỗi kết nối từ biến môi trường (ưu tiên) hoặc từ cấu hình appsettings / User Secrets
string GetConnectionString(IConfiguration configuration)
{
    var envConn = Environment.GetEnvironmentVariable("EDUHUB_CONNECTION_STRING");
    if (!string.IsNullOrWhiteSpace(envConn))
    {
        return envConn;
    }

    return configuration.GetConnectionString("EduHubDb")
        ?? throw new InvalidOperationException("Chưa cấu hình chuỗi kết nối 'EduHubDb'.");
}

// Endpoint kiểm tra nhanh trạng thái máy chủ
app.MapGet("/", () => Results.Ok(new
{
    service = "EduHub Mini REST API",
    version = "v1.0",
    endpoints = new[]
    {
        "GET    /api/v1/courses/{courseId}/registrations",
        "POST   /api/v1/courses/{courseId}/registrations",
        "PATCH  /api/v1/courses/{courseId}/registrations/{registrationId}",
        "DELETE /api/v1/courses/{courseId}/registrations/{registrationId}"
    }
}));

var coursesGroup = app.MapGroup("/api/v1/courses/{courseId:int}/registrations");

// ============================================================================
// 1. GET /api/v1/courses/{courseId}/registrations
//    Xem danh sách phiếu đăng ký của một khoá học (có hỗ trợ lọc ?status=...)
// ============================================================================
coursesGroup.MapGet("", async (
    int courseId,
    string? status,
    HttpContext httpContext,
    IConfiguration config,
    CancellationToken ct) =>
{
    if (courseId <= 0)
    {
        return Results.Problem(
            type: "https://eduhub.dthu.edu.vn/problems/invalid-parameter",
            title: "Invalid Course ID",
            detail: "Tham số courseId phải là số nguyên dương.",
            statusCode: StatusCodes.Status400BadRequest,
            instance: httpContext.Request.Path.Value);
    }

    if (!string.IsNullOrWhiteSpace(status) && !AllowedStatuses.Contains(status))
    {
        return Results.Problem(
            type: "https://eduhub.dthu.edu.vn/problems/invalid-status",
            title: "Invalid Registration Status",
            detail: "Tham số lọc status chỉ chấp nhận: pending, confirmed, cancelled.",
            statusCode: StatusCodes.Status400BadRequest,
            instance: httpContext.Request.Path.Value);
    }

    await using var conn = new NpgsqlConnection(GetConnectionString(config));
    await conn.OpenAsync(ct);

    // Kiểm tra khoá học có tồn tại không (sử dụng tham số @courseId, không nối chuỗi)
    await using (var checkCourseCmd = new NpgsqlCommand(
        "SELECT 1 FROM courses WHERE id = @courseId;", conn))
    {
        checkCourseCmd.Parameters.AddWithValue("courseId", courseId);
        var exists = await checkCourseCmd.ExecuteScalarAsync(ct);
        if (exists is null)
        {
            return Results.Problem(
                type: "https://eduhub.dthu.edu.vn/problems/course-not-found",
                title: "Course Not Found",
                detail: $"Không tìm thấy khoá học có courseId = {courseId}.",
                statusCode: StatusCodes.Status404NotFound,
                instance: httpContext.Request.Path.Value);
        }
    }

    const string sql = """
        SELECT r.id, r.member_id, m.full_name, m.email, r.course_id, r.status, r.registered_at
        FROM registrations r
        JOIN members m ON m.id = r.member_id
        WHERE r.course_id = @courseId
          AND (@status IS NULL OR r.status = @status)
        ORDER BY r.id ASC;
        """;

    await using var cmd = new NpgsqlCommand(sql, conn);
    cmd.Parameters.AddWithValue("courseId", courseId);
    cmd.Parameters.Add(new NpgsqlParameter("status", NpgsqlTypes.NpgsqlDbType.Varchar)
    {
        Value = string.IsNullOrWhiteSpace(status) ? DBNull.Value : status
    });

    var registrations = new List<RegistrationListItemResponse>();
    await using var reader = await cmd.ExecuteReaderAsync(ct);
    while (await reader.ReadAsync(ct))
    {
        registrations.Add(new RegistrationListItemResponse(
            Id: reader.GetInt32(0),
            MemberId: reader.GetInt32(1),
            MemberName: reader.GetString(2),
            MemberEmail: reader.GetString(3),
            CourseId: reader.GetInt32(4),
            Status: reader.GetString(5),
            RegisteredAt: reader.GetFieldValue<DateTimeOffset>(6)));
    }

    return Results.Ok(registrations);
});

// ============================================================================
// 2. POST /api/v1/courses/{courseId}/registrations
//    Tạo phiếu đăng ký mới cho khoá học (trả 201 Created hoặc 409 Conflict RFC 9457)
// ============================================================================
coursesGroup.MapPost("", async (
    int courseId,
    CreateRegistrationRequest? request,
    HttpContext httpContext,
    IConfiguration config,
    CancellationToken ct) =>
{
    if (courseId <= 0 || request is null || request.MemberId <= 0)
    {
        return Results.Problem(
            type: "https://eduhub.dthu.edu.vn/problems/invalid-request",
            title: "Invalid Registration Request",
            detail: "courseId và memberId phải là số nguyên dương hợp lệ.",
            statusCode: StatusCodes.Status400BadRequest,
            instance: httpContext.Request.Path.Value);
    }

    await using var conn = new NpgsqlConnection(GetConnectionString(config));
    await conn.OpenAsync(ct);

    // Kiểm tra khoá học tồn tại và lấy sức chứa (capacity)
    int courseCapacity;
    await using (var courseCmd = new NpgsqlCommand(
        "SELECT capacity FROM courses WHERE id = @courseId;", conn))
    {
        courseCmd.Parameters.AddWithValue("courseId", courseId);
        var capObj = await courseCmd.ExecuteScalarAsync(ct);
        if (capObj is null)
        {
            return Results.Problem(
                type: "https://eduhub.dthu.edu.vn/problems/course-not-found",
                title: "Course Not Found",
                detail: $"Không tìm thấy khoá học có courseId = {courseId}.",
                statusCode: StatusCodes.Status404NotFound,
                instance: httpContext.Request.Path.Value);
        }
        courseCapacity = Convert.ToInt32(capObj);
    }

    // Kiểm tra thành viên tồn tại
    await using (var memberCmd = new NpgsqlCommand(
        "SELECT 1 FROM members WHERE id = @memberId;", conn))
    {
        memberCmd.Parameters.AddWithValue("memberId", request.MemberId);
        var memberExists = await memberCmd.ExecuteScalarAsync(ct);
        if (memberExists is null)
        {
            return Results.Problem(
                type: "https://eduhub.dthu.edu.vn/problems/member-not-found",
                title: "Member Not Found",
                detail: $"Không tìm thấy thành viên có memberId = {request.MemberId}.",
                statusCode: StatusCodes.Status404NotFound,
                instance: httpContext.Request.Path.Value);
        }
    }

    // Kiểm tra sức chứa khoá học (chỉ tính các phiếu chưa huỷ)
    await using (var countCmd = new NpgsqlCommand(
        "SELECT COUNT(id) FROM registrations WHERE course_id = @courseId AND status <> 'cancelled';", conn))
    {
        countCmd.Parameters.AddWithValue("courseId", courseId);
        var activeCount = Convert.ToInt64(await countCmd.ExecuteScalarAsync(ct));
        if (activeCount >= courseCapacity)
        {
            return Results.Problem(
                type: "https://eduhub.dthu.edu.vn/problems/course-capacity-exceeded",
                title: "Course Capacity Exceeded",
                detail: $"Khoá học có courseId = {courseId} đã đạt tối đa sĩ số ({courseCapacity}).",
                statusCode: StatusCodes.Status409Conflict,
                instance: httpContext.Request.Path.Value);
        }
    }

    // Thêm phiếu đăng ký mới với trạng thái mặc định 'pending'
    const string insertSql = """
        INSERT INTO registrations (member_id, course_id)
        VALUES (@memberId, @courseId)
        RETURNING id, member_id, course_id, status;
        """;

    try
    {
        await using var insertCmd = new NpgsqlCommand(insertSql, conn);
        insertCmd.Parameters.AddWithValue("memberId", request.MemberId);
        insertCmd.Parameters.AddWithValue("courseId", courseId);

        await using var reader = await insertCmd.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);

        var created = new RegistrationResponse(
            Id: reader.GetInt32(0),
            MemberId: reader.GetInt32(1),
            CourseId: reader.GetInt32(2),
            Status: reader.GetString(3));

        return Results.Created(
            $"/api/v1/courses/{courseId}/registrations/{created.Id}",
            created);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        // Trả về lỗi trùng đăng ký theo đúng chuẩn Problem Details (RFC 9457)
        return Results.Problem(
            type: "https://eduhub.dthu.edu.vn/problems/duplicate-registration",
            title: "Duplicate Registration",
            detail: $"Thành viên có memberId = {request.MemberId} đã tồn tại phiếu đăng ký cho khoá học có courseId = {courseId}.",
            statusCode: StatusCodes.Status409Conflict,
            instance: httpContext.Request.Path.Value);
    }
});

// ============================================================================
// 3. PATCH /api/v1/courses/{courseId}/registrations/{registrationId}
//    Xác nhận đăng ký (hoặc cập nhật trạng thái phiếu không dùng động từ trên URI)
// ============================================================================
coursesGroup.MapPatch("/{registrationId:int}", async (
    int courseId,
    int registrationId,
    UpdateRegistrationStatusRequest? request,
    HttpContext httpContext,
    IConfiguration config,
    CancellationToken ct) =>
{
    if (courseId <= 0 || registrationId <= 0 || request is null || string.IsNullOrWhiteSpace(request.Status))
    {
        return Results.Problem(
            type: "https://eduhub.dthu.edu.vn/problems/invalid-request",
            title: "Invalid Status Update Request",
            detail: "Cần cung cấp courseId, registrationId hợp lệ và trường status trong JSON body.",
            statusCode: StatusCodes.Status400BadRequest,
            instance: httpContext.Request.Path.Value);
    }

    var targetStatus = request.Status.Trim().ToLowerInvariant();
    if (!AllowedStatuses.Contains(targetStatus))
    {
        return Results.Problem(
            type: "https://eduhub.dthu.edu.vn/problems/invalid-status",
            title: "Invalid Registration Status",
            detail: "Giá trị status chỉ chấp nhận: pending, confirmed, cancelled.",
            statusCode: StatusCodes.Status400BadRequest,
            instance: httpContext.Request.Path.Value);
    }

    await using var conn = new NpgsqlConnection(GetConnectionString(config));
    await conn.OpenAsync(ct);

    string? currentStatus = null;
    await using (var selectCmd = new NpgsqlCommand(
        "SELECT status FROM registrations WHERE id = @registrationId AND course_id = @courseId;", conn))
    {
        selectCmd.Parameters.AddWithValue("registrationId", registrationId);
        selectCmd.Parameters.AddWithValue("courseId", courseId);
        currentStatus = await selectCmd.ExecuteScalarAsync(ct) as string;
    }

    if (currentStatus is null)
    {
        return Results.Problem(
            type: "https://eduhub.dthu.edu.vn/problems/registration-not-found",
            title: "Registration Not Found",
            detail: $"Không tìm thấy phiếu đăng ký id = {registrationId} thuộc khoá học courseId = {courseId}.",
            statusCode: StatusCodes.Status404NotFound,
            instance: httpContext.Request.Path.Value);
    }

    if (currentStatus == "cancelled" && targetStatus == "confirmed")
    {
        return Results.Problem(
            type: "https://eduhub.dthu.edu.vn/problems/invalid-state-transition",
            title: "Invalid Registration State Transition",
            detail: "Phiếu đăng ký đã bị huỷ (cancelled) nên không thể chuyển sang trạng thái xác nhận (confirmed).",
            statusCode: StatusCodes.Status409Conflict,
            instance: httpContext.Request.Path.Value);
    }

    const string updateSql = """
        UPDATE registrations
        SET status = @status
        WHERE id = @registrationId AND course_id = @courseId
        RETURNING id, member_id, course_id, status;
        """;

    await using var updateCmd = new NpgsqlCommand(updateSql, conn);
    updateCmd.Parameters.AddWithValue("status", targetStatus);
    updateCmd.Parameters.AddWithValue("registrationId", registrationId);
    updateCmd.Parameters.AddWithValue("courseId", courseId);

    await using var reader = await updateCmd.ExecuteReaderAsync(ct);
    await reader.ReadAsync(ct);

    return Results.Ok(new RegistrationResponse(
        Id: reader.GetInt32(0),
        MemberId: reader.GetInt32(1),
        CourseId: reader.GetInt32(2),
        Status: reader.GetString(3)));
});

// ============================================================================
// 4. DELETE /api/v1/courses/{courseId}/registrations/{registrationId}
//    Huỷ phiếu đăng ký (soft-cancel: chuyển status sang 'cancelled')
// ============================================================================
coursesGroup.MapDelete("/{registrationId:int}", async (
    int courseId,
    int registrationId,
    HttpContext httpContext,
    IConfiguration config,
    CancellationToken ct) =>
{
    if (courseId <= 0 || registrationId <= 0)
    {
        return Results.Problem(
            type: "https://eduhub.dthu.edu.vn/problems/invalid-parameter",
            title: "Invalid Identifier",
            detail: "courseId và registrationId phải là số nguyên dương.",
            statusCode: StatusCodes.Status400BadRequest,
            instance: httpContext.Request.Path.Value);
    }

    await using var conn = new NpgsqlConnection(GetConnectionString(config));
    await conn.OpenAsync(ct);

    string? currentStatus = null;
    await using (var selectCmd = new NpgsqlCommand(
        "SELECT status FROM registrations WHERE id = @registrationId AND course_id = @courseId;", conn))
    {
        selectCmd.Parameters.AddWithValue("registrationId", registrationId);
        selectCmd.Parameters.AddWithValue("courseId", courseId);
        currentStatus = await selectCmd.ExecuteScalarAsync(ct) as string;
    }

    if (currentStatus is null)
    {
        return Results.Problem(
            type: "https://eduhub.dthu.edu.vn/problems/registration-not-found",
            title: "Registration Not Found",
            detail: $"Không tìm thấy phiếu đăng ký id = {registrationId} thuộc khoá học courseId = {courseId}.",
            statusCode: StatusCodes.Status404NotFound,
            instance: httpContext.Request.Path.Value);
    }

    if (currentStatus == "cancelled")
    {
        return Results.Problem(
            type: "https://eduhub.dthu.edu.vn/problems/already-cancelled",
            title: "Registration Already Cancelled",
            detail: $"Phiếu đăng ký id = {registrationId} đã ở trạng thái 'cancelled' trước đó.",
            statusCode: StatusCodes.Status409Conflict,
            instance: httpContext.Request.Path.Value);
    }

    const string cancelSql = """
        UPDATE registrations
        SET status = 'cancelled'
        WHERE id = @registrationId AND course_id = @courseId
        RETURNING id, member_id, course_id, status;
        """;

    await using var cancelCmd = new NpgsqlCommand(cancelSql, conn);
    cancelCmd.Parameters.AddWithValue("registrationId", registrationId);
    cancelCmd.Parameters.AddWithValue("courseId", courseId);

    await using var reader = await cancelCmd.ExecuteReaderAsync(ct);
    await reader.ReadAsync(ct);

    return Results.Ok(new RegistrationResponse(
        Id: reader.GetInt32(0),
        MemberId: reader.GetInt32(1),
        CourseId: reader.GetInt32(2),
        Status: reader.GetString(3)));
});

app.Run();

// ============================================================================
// Khai báo DTO (Data Transfer Objects) & tập trạng thái hợp lệ
// ============================================================================
public partial class Program
{
    internal static readonly HashSet<string> AllowedStatuses = new(StringComparer.Ordinal)
    {
        "pending",
        "confirmed",
        "cancelled"
    };
}

public sealed record CreateRegistrationRequest(int MemberId);

public sealed record UpdateRegistrationStatusRequest(string? Status);

public sealed record RegistrationResponse(
    int Id,
    int MemberId,
    int CourseId,
    string Status);

public sealed record RegistrationListItemResponse(
    int Id,
    int MemberId,
    string MemberName,
    string MemberEmail,
    int CourseId,
    string Status,
    DateTimeOffset RegisteredAt);
