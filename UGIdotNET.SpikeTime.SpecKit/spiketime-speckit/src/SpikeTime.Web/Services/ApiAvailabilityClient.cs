using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace SpikeTime.Web.Services;

public enum ApiAvailabilityStatus
{
    Available,
    Unavailable
}

public enum ApiAvailabilityFailureCategory
{
    ApiUnreachable,
    ApiRejected,
    MalformedResponse,
    Timeout
}

public sealed record ApiAvailabilityResult(
    ApiAvailabilityStatus Status,
    ApiAvailabilityFailureCategory? FailureCategory);

public sealed class ApiAvailabilityClient
{
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(3);
    private static readonly EventId UnavailableEvent = new(5200, "ApiAvailabilityUnavailable");
    private readonly HttpClient _httpClient;
    private readonly ILogger<ApiAvailabilityClient> _logger;

    public ApiAvailabilityClient(HttpClient httpClient, ILogger<ApiAvailabilityClient> logger)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentNullException.ThrowIfNull(logger);
        if (httpClient.BaseAddress is null)
        {
            throw new InvalidOperationException(
                "The API availability client requires the AppHost service reference for endpoint 'api'.");
        }

        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<ApiAvailabilityResult> CheckAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(RequestTimeout);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.CacheControl = new CacheControlHeaderValue
        {
            NoCache = true,
            NoStore = true
        };

        try
        {
            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                timeout.Token);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return Unavailable(ApiAvailabilityFailureCategory.ApiRejected);
            }

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var document = await JsonDocument.ParseAsync(
                stream,
                cancellationToken: timeout.Token);

            if (IsAvailableResponse(document.RootElement))
            {
                return new ApiAvailabilityResult(ApiAvailabilityStatus.Available, null);
            }

            return Unavailable(ApiAvailabilityFailureCategory.MalformedResponse);
        }
        catch (HttpRequestException)
        {
            return Unavailable(ApiAvailabilityFailureCategory.ApiUnreachable);
        }
        catch (IOException)
        {
            return Unavailable(ApiAvailabilityFailureCategory.ApiUnreachable);
        }
        catch (JsonException)
        {
            return Unavailable(ApiAvailabilityFailureCategory.MalformedResponse);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            return Unavailable(ApiAvailabilityFailureCategory.Timeout);
        }
    }

    private ApiAvailabilityResult Unavailable(ApiAvailabilityFailureCategory category)
    {
        _logger.LogWarning(
            UnavailableEvent,
            "Dependency api is unavailable. Category: {Category}.",
            category);
        return new ApiAvailabilityResult(ApiAvailabilityStatus.Unavailable, category);
    }

    private static bool IsAvailableResponse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var properties = root.EnumerateObject().ToArray();
        return properties.Length == 1
            && properties[0].NameEquals("status")
            && properties[0].Value.ValueKind == JsonValueKind.String
            && properties[0].Value.GetString() == "available";
    }
}
