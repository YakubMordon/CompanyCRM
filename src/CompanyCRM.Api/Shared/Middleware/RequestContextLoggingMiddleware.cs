using System.Diagnostics;
using System.Security.Claims;

namespace CompanyCRM.Api.Shared.Middleware;

/// <summary>
/// Enriches every HTTP request with a structured <see cref="ILogger"/> scope containing
/// tenant and user context, and logs request completion with elapsed duration for Aspire Structured Logs.
/// </summary>
public sealed class RequestContextLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestContextLoggingMiddleware> _logger;

    public RequestContextLoggingMiddleware(
        RequestDelegate next,
        ILogger<RequestContextLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, ITenantContext tenantContext)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        if (path.Equals("/health", StringComparison.OrdinalIgnoreCase) ||
            path.Equals("/alive", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";
        var userRole = context.User.FindFirstValue(ClaimTypes.Role) ?? "none";

        var scopeState = new Dictionary<string, object?>
        {
            ["TenantId"] = tenantContext.TenantId,
            ["TenantSlug"] = tenantContext.TenantSlug,
            ["UserId"] = userId,
            ["UserRole"] = userRole
        };

        using (_logger.BeginScope(scopeState))
        {
            var start = Stopwatch.GetTimestamp();
            await _next(context);
            var elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var statusCode = context.Response.StatusCode;

            if (statusCode >= StatusCodes.Status500InternalServerError)
            {
                _logger.LogError(
                    "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:0.0} ms",
                    context.Request.Method,
                    path,
                    statusCode,
                    elapsedMs);
            }
            else if (statusCode >= StatusCodes.Status400BadRequest)
            {
                _logger.LogWarning(
                    "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:0.0} ms",
                    context.Request.Method,
                    path,
                    statusCode,
                    elapsedMs);
            }
            else
            {
                _logger.LogInformation(
                    "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs:0.0} ms",
                    context.Request.Method,
                    path,
                    statusCode,
                    elapsedMs);
            }
        }
    }
}
