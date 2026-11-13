using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace SpikeTime.ServiceDefaults;

internal sealed class SanitizedExceptionHandler(ILogger<SanitizedExceptionHandler> logger) : IExceptionHandler
{
    private static readonly EventId UnexpectedFailureEvent = new(5100, "UnexpectedRequestFailure");

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        logger.LogError(
            UnexpectedFailureEvent,
            "Request failed. Category: unexpected_application_error.");

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        httpContext.Response.ContentType = "application/json";
        httpContext.Response.Headers.CacheControl = "no-store";
        await JsonSerializer.SerializeAsync(
            httpContext.Response.Body,
            new { status = "error" },
            options: null,
            cancellationToken: cancellationToken);

        return true;
    }
}
