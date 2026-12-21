using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using EduHub.Api.Caching;
using EduHub.Api.Data;
using EduHub.Api.Diagnostics;
using EduHub.Api.Domain;
using EduHub.Api.FakeWeather;
using EduHub.Api.Middleware;
using EduHub.Api.Security;
using EduHub.Api.Services;
using EduHub.Api.Weather;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.IdentityModel.Tokens;
using Polly;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

builder.Services.AddControllers().AddJsonOptions(o =>
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddRouting(o => o.LowercaseUrls = true);

builder.Services.AddSingleton<SqlCommandCounter>();
builder.Services.AddDbContext<AppDbContext>((sp, opt) => opt
    .UseNpgsql(cfg.GetConnectionString("Default"))
    .AddInterceptors(sp.GetRequiredService<SqlCommandCounter>()));

builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<ICourseRepository, CourseRepository>();
builder.Services.AddScoped<ICourseService, CourseService>();
builder.Services.AddScoped<IMemberService, MemberService>();
builder.Services.AddScoped<IRegistrationService, RegistrationService>();

// Caching (IMemoryCache + Redis)
builder.Services.AddMemoryCache();
builder.Services.AddStackExchangeRedisCache(o =>
{
    o.Configuration = cfg["Redis:ConnectionString"];
    o.InstanceName = "eduhub:";
});
builder.Services.AddSingleton<ICourseCache, CourseCache>();

// Output Caching
builder.Services.AddOutputCache(o => o.AddPolicy(CachePolicies.Catalog, b => b
    .Expire(TimeSpan.FromSeconds(60))
    .Tag(CachePolicies.CoursesTag)
    .SetVaryByHeader("Origin")));

// Typed HttpClient + Resilience
builder.Services.AddHttpClient<WeatherClient>(client =>
    {
        client.BaseAddress = new Uri(cfg["Weather:BaseUrl"]!);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("EduHub/1.0");
    })
    .AddStandardResilienceHandler(o =>
    {
        o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(cfg.GetValue("Weather:AttemptTimeoutSeconds", 5));
        o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(cfg.GetValue("Weather:TotalTimeoutSeconds", 20));
        o.Retry.MaxRetryAttempts = cfg.GetValue("Weather:MaxRetryAttempts", 3);
        o.Retry.Delay = TimeSpan.FromMilliseconds(cfg.GetValue("Weather:RetryDelayMs", 1000));
        o.Retry.BackoffType = DelayBackoffType.Exponential;
        o.Retry.UseJitter = true;
        o.Retry.DisableForUnsafeHttpMethods();
        o.CircuitBreaker.FailureRatio = 0.5;
        o.CircuitBreaker.MinimumThroughput = cfg.GetValue("Weather:CircuitMinimumThroughput", 10);
        o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(cfg.GetValue("Weather:CircuitSamplingSeconds", 30));
        o.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(cfg.GetValue("Weather:CircuitBreakSeconds", 5));
    });
if (builder.Environment.IsDevelopment())
    builder.Services.AddSingleton<FakeWeatherState>();

// Identity + JWT
builder.Services.AddIdentityCore<ApplicationUser>(o =>
    {
        o.Password.RequiredLength = 8;
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>();
builder.Services.AddScoped<ITokenService, TokenService>();

var jwtSecret = cfg["Jwt:SecretKey"];
if (string.IsNullOrWhiteSpace(jwtSecret) && !EF.IsDesignTime)
    throw new InvalidOperationException(
        "Jwt:SecretKey is missing. Set it with user-secrets or the environment variable Jwt__SecretKey (at least 32 characters).");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o => o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,   ValidIssuer = cfg["Jwt:Issuer"],
        ValidateAudience = true, ValidAudience = cfg["Jwt:Audience"],
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret ?? new string('x', 32))),
        ClockSkew = TimeSpan.FromMinutes(1),
    });
builder.Services.AddAuthorization();

// Authorization policies + CORS
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthPolicies.AdminOnly, p => p.RequireRole(IdentitySeeder.AdminRole))
    .AddPolicy(AuthPolicies.CanDeleteCourses, p =>
        p.RequireClaim(IdentitySeeder.PermissionClaim, IdentitySeeder.CoursesDeletePermission));

builder.Services.AddCors(o => o.AddPolicy(AuthPolicies.CorsFrontend, p => p
    .WithOrigins(cfg.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
    app.MapDiagnostics();
    app.MapFakeWeather();
}

if (app.Environment.IsDevelopment() && !EF.IsDesignTime)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db);
    await IdentitySeeder.SeedAsync(scope.ServiceProvider, cfg);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<RequestTimingMiddleware>();
app.UseCors(AuthPolicies.CorsFrontend);
app.UseAuthentication();
app.UseAuthorization();
app.UseOutputCache();
app.MapControllers();
app.Run();
