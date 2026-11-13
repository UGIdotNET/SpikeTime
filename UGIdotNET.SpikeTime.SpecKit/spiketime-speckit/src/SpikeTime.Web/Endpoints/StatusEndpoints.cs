using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SpikeTime.Web.Services;

namespace SpikeTime.Web.Endpoints;

public static class StatusEndpoints
{
    public static IEndpointRouteBuilder MapStatusEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/health", async (
            ApiAvailabilityClient availabilityClient,
            HttpContext context) =>
        {
            var result = await availabilityClient.CheckAsync(context.RequestAborted);
            return result.Status == ApiAvailabilityStatus.Available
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
