using System.Net;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SpikeTime.Web.Services;

namespace SpikeTime.UnitTests;

public sealed class ApiAvailabilityClientTests
{
    [Fact]
    public async Task AcceptsOnlyExactAvailableResponseAndDoesNotCacheSuccess()
    {
        var handler = new QueueHandler(
            JsonResponse(HttpStatusCode.OK, """{"status":"available"}"""),
            JsonResponse(HttpStatusCode.ServiceUnavailable, """{"status":"unavailable"}"""));
        var client = CreateClient(handler);

        var first = await client.CheckAsync(CancellationToken.None);
        var second = await client.CheckAsync(CancellationToken.None);

        Assert.Equal(ApiAvailabilityStatus.Available, first.Status);
        Assert.Equal(ApiAvailabilityStatus.Unavailable, second.Status);
        Assert.Equal(2, handler.RequestCount);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, """{"status":"unavailable"}""")]
    [InlineData(HttpStatusCode.OK, """{"status":"available","extra":true}""")]
    [InlineData(HttpStatusCode.OK, """{"status":1}""")]
    [InlineData(HttpStatusCode.OK, """{"Status":"available"}""")]
    [InlineData(HttpStatusCode.OK, "[]")]
    [InlineData(HttpStatusCode.OK, "not json")]
    [InlineData(HttpStatusCode.ServiceUnavailable, """{"status":"available"}""")]
    public async Task RejectsNonSuccessMalformedAndExtraFieldResponses(
        HttpStatusCode statusCode,
        string body)
    {
        var client = CreateClient(new QueueHandler(JsonResponse(statusCode, body)));

        var result = await client.CheckAsync(CancellationToken.None);

        Assert.Equal(ApiAvailabilityStatus.Unavailable, result.Status);
    }

    [Fact]
    public async Task ConnectionFailureIsUnavailableWithoutRetry()
    {
        var handler = new QueueHandler(_ => throw new HttpRequestException("private connection detail"));
        var client = CreateClient(handler);

        var result = await client.CheckAsync(CancellationToken.None);

        Assert.Equal(ApiAvailabilityStatus.Unavailable, result.Status);
        Assert.Equal(1, handler.RequestCount);
    }

    [Fact]
    public async Task InternalRequestTimeoutIsUnavailable()
    {
        var handler = new QueueHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var client = CreateClient(handler);

        var result = await client.CheckAsync(CancellationToken.None);

        Assert.Equal(ApiAvailabilityStatus.Unavailable, result.Status);
        Assert.Equal(ApiAvailabilityFailureCategory.Timeout, result.FailureCategory);
    }

    [Fact]
    public async Task CallerCancellationPropagates()
    {
        using var cancellation = new CancellationTokenSource();
        var handler = new QueueHandler(async (_, cancellationToken) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var client = CreateClient(handler);
        var request = client.CheckAsync(cancellation.Token);

        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
    }

    private static ApiAvailabilityClient CreateClient(QueueHandler handler)
    {
        var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://api")
        };
        return new ApiAvailabilityClient(httpClient, NullLogger<ApiAvailabilityClient>.Instance);
    }

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string body) =>
        new(statusCode)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };

    private sealed class QueueHandler(params Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>[] responses)
        : HttpMessageHandler
    {
        private int _requestCount;

        public int RequestCount => _requestCount;

        public QueueHandler(params HttpResponseMessage[] responses)
            : this(responses.Select<HttpResponseMessage, Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>>(
                response => (_, _) => Task.FromResult(response)).ToArray())
        {
        }

        public QueueHandler(Func<HttpRequestMessage, HttpResponseMessage> response)
            : this((request, _) => Task.FromResult(response(request)))
        {
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var index = Interlocked.Increment(ref _requestCount) - 1;
            return responses[Math.Min(index, responses.Length - 1)](request, cancellationToken);
        }
    }
}
