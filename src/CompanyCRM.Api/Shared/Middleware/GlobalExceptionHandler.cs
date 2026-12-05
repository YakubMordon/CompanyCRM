using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace CompanyCRM.Api.Shared.Middleware;

/// <summary>
/// Global exception handler that records exceptions on the active OpenTelemetry <see cref="Activity"/>,
/// emits structured logs for Aspire observability, and writes RFC 7807 <see cref="ProblemDetails"/> responses.
/// </summary>
public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetailsService;
    private readonly IHostEnvironment _environment;
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(
        IProblemDetailsService problemDetailsService,
        IHostEnvironment environment,
        ILogger<GlobalExceptionHandler> logger)
    {
        _problemDetailsService = problemDetailsService;
        _environment = environment;
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title) = exception switch
        {
            KeyNotFoundException => (StatusCodes.Status404NotFound, "Resource not found"),
            UnauthorizedAccessException => (StatusCodes.Status403Forbidden, "Access denied"),
            ArgumentNullException or ArgumentException => (StatusCodes.Status400BadRequest, "Invalid request"),
            InvalidOperationException => (StatusCodes.Status409Conflict, "Operation conflict"),
            _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred")
        };

        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;
        var tenantContext = httpContext.RequestServices?.GetService<ITenantContext>();
        var tenantId = tenantContext?.TenantId;

        var activity = Activity.Current;
        if (activity is not null)
        {
            activity.SetStatus(ActivityStatusCode.Error, exception.Message);
            activity.AddException(exception);
        }

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(
                exception,
                "Unhandled exception for {Method} {Path} -> {StatusCode} (TraceId: {TraceId}, TenantId: {TenantId})",
                httpContext.Request.Method,
                httpContext.Request.Path.Value,
                statusCode,
                traceId,
                tenantId);
        }
        else
        {
            _logger.LogWarning(
                exception,
                "Handled domain/request exception for {Method} {Path} -> {StatusCode}: {Message} (TraceId: {TraceId}, TenantId: {TenantId})",
                httpContext.Request.Method,
                httpContext.Request.Path.Value,
                statusCode,
                exception.Message,
                traceId,
                tenantId);
        }

        httpContext.Response.StatusCode = statusCode;

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = statusCode >= StatusCodes.Status500InternalServerError && !_environment.IsDevelopment() && !_environment.IsEnvironment("Testing")
                ? "An unexpected error occurred. Use the traceId when contacting support."
                : exception.Message,
            Instance = httpContext.Request.Path.Value
        };

        problemDetails.Extensions["traceId"] = traceId;
        if (tenantId.HasValue)
        {
            problemDetails.Extensions["tenantId"] = tenantId.Value;
        }

        return await _problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problemDetails
        });
    }
}
