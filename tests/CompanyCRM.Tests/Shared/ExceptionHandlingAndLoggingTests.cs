using CompanyCRM.Api.Shared.Middleware;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace CompanyCRM.Tests.Shared;

public class ExceptionHandlingAndLoggingTests
{
    [Theory]
    [InlineData(typeof(KeyNotFoundException), StatusCodes.Status404NotFound)]
    [InlineData(typeof(UnauthorizedAccessException), StatusCodes.Status403Forbidden)]
    [InlineData(typeof(ArgumentException), StatusCodes.Status400BadRequest)]
    [InlineData(typeof(InvalidOperationException), StatusCodes.Status409Conflict)]
    [InlineData(typeof(Exception), StatusCodes.Status500InternalServerError)]
    public async Task GlobalExceptionHandler_MapsExceptionsToExpectedStatusCodes_AndWritesProblemDetails(
        Type exceptionType,
        int expectedStatusCode)
    {
        var exception = (Exception)Activator.CreateInstance(exceptionType, "Test error message")!;

        ProblemDetailsContext? capturedContext = null;
        var problemDetailsService = new Mock<IProblemDetailsService>();
        problemDetailsService
            .Setup(s => s.TryWriteAsync(It.IsAny<ProblemDetailsContext>()))
            .Callback<ProblemDetailsContext>(ctx => capturedContext = ctx)
            .ReturnsAsync(true);

        var env = new Mock<IHostEnvironment>();
        env.Setup(e => e.EnvironmentName).Returns("Development");

        var logger = new Mock<ILogger<GlobalExceptionHandler>>();

        var handler = new GlobalExceptionHandler(
            problemDetailsService.Object,
            env.Object,
            logger.Object);

        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = "GET";
        httpContext.Request.Path = "/api/test";
        httpContext.TraceIdentifier = "test-trace-123";

        var handled = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        handled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(expectedStatusCode);
        capturedContext.Should().NotBeNull();
        capturedContext!.ProblemDetails.Status.Should().Be(expectedStatusCode);
        capturedContext.ProblemDetails.Extensions.Should().ContainKey("traceId");
    }
}
