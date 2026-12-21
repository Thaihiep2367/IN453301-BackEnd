using System.Text.Json;
using System.Text.Json.Serialization;
using EduHub.Api.Data;
using EduHub.Api.Domain;
using EduHub.Api.Middleware;
using EduHub.Api.Services;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog(preserveStaticLogger: true, configureLogger: (ctx, services, lc) =>
{
    lc.MinimumLevel.Information()
      .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
      .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
      .ReadFrom.Services(services)
      .Enrich.FromLogContext()
      .Enrich.WithMachineName()
      .Enrich.WithProperty("Application", "EduHub.Api")
      .WriteTo.Console(outputTemplate:
          "[{Timestamp:HH:mm:ss} {Level:u3}] {CorrelationId} {Message:lj}{NewLine}{Exception}");

    if (ctx.HostingEnvironment.IsDevelopment())
        lc.MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Information);

    var logPath = ctx.Configuration["LogFile:Path"];
    if (!string.IsNullOrWhiteSpace(logPath))
        lc.WriteTo.File(new CompactJsonFormatter(),
            Path.Combine(ctx.HostingEnvironment.ContentRootPath, logPath),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: ctx.Configuration.GetValue("LogFile:RetainedFiles", 14));
});

builder.Services.AddControllers().AddJsonOptions(o =>
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddRouting(o => o.LowercaseUrls = true);

builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<ICourseRepository, CourseRepository>();
builder.Services.AddScoped<ICourseService, CourseService>();
builder.Services.AddScoped<IMemberService, MemberService>();
builder.Services.AddScoped<IRegistrationService, RegistrationService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

if (!EF.IsDesignTime)
{
    var migrate = app.Configuration.GetValue<bool>("Database:AutoMigrate");
    var seed = app.Configuration.GetValue<bool>("Database:Seed");
    if (migrate || seed)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (migrate) await db.Database.MigrateAsync();
        if (seed) await DbSeeder.SeedAsync(db);
    }
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseSerilogRequestLogging(o => o.Logger = app.Services.GetRequiredService<Serilog.ILogger>());
app.MapControllers();
app.MapHealthChecks("/health");
app.Run();

public partial class Program;
