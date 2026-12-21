using Serilog.Context;

namespace EduHub.Api.Middleware;

public class CorrelationIdMiddleware
{
    public const string HeaderName = "X-Correlation-Id";
    private const int MaxLength = 64;

    private readonly RequestDelegate _next;
    public CorrelationIdMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext ctx)
    {
        var id = ctx.Request.Headers[HeaderName].FirstOrDefault();
        if (!IsSafe(id))
            id = Guid.NewGuid().ToString("N");

        ctx.Response.Headers[HeaderName] = id;
        using (LogContext.PushProperty("CorrelationId", id))
            await _next(ctx);
    }

    private static bool IsSafe(string? id)
        => !string.IsNullOrEmpty(id)
           && id.Length <= MaxLength
           && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}
