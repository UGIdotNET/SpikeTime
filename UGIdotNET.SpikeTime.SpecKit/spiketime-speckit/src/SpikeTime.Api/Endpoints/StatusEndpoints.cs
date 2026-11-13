using SpikeTime.Application.Availability;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace SpikeTime.Api.Endpoints;

public static class StatusEndpoints
{
    public static IEndpointRouteBuilder MapStatusEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/health", async (
            CheckAvailability checkAvailability,
            HttpContext context) =>
        {
            var result = await checkAvailability.ExecuteAsync(context.RequestAborted);
            return result.Status == AvailabilityStatus.Available
                ? Status(context, "available", StatusCodes.Status200OK)
                : Status(context, "unavailable", StatusCodes.Status503ServiceUnavailable);
        });

        endpoints.MapGet("/alive", (HttpContext context) =>
            Status(context, "alive", StatusCodes.Status200OK));

        return endpoints;
    }

    private static IResult Status(HttpContext context, string status, int statusCode)
    {
        context.Response.Headers.CacheControl = "no-store";
        return Results.Json(new { status }, statusCode: statusCode);
    }
}
