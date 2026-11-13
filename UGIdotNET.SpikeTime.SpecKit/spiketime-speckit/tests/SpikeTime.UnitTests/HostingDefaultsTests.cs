using System.Net;
using System.Net.Http;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.ServiceDiscovery;
using OpenTelemetry.Trace;

namespace SpikeTime.UnitTests;

public sealed class HostingDefaultsTests
{
    [Fact]
    public async Task DefaultHttpClientDoesNotRetryProbeResponses()
    {
        var handler = new CountingHandler();
        var builder = Host.CreateApplicationBuilder();
        builder.AddServiceDefaults();
        builder.Services.AddHttpClient("probe")
            .ConfigurePrimaryHttpMessageHandler(() => handler);

        using var host = builder.Build();
        var clientFactory = host.Services.GetRequiredService<IHttpClientFactory>();
        using var client = clientFactory.CreateClient("probe");

        using var response = await client.GetAsync("http://127.0.0.1/health");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(1, handler.RequestCount);
        Assert.NotNull(host.Services.GetService<TracerProvider>());
        Assert.NotNull(host.Services.GetService<IServiceEndpointProviderFactory>());
    }

    [Fact]
    public async Task UnexpectedExceptionsUseSanitizedResponseInDevelopment()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Environment.EnvironmentName = Environments.Development;
        builder.AddServiceDefaults();
        using var host = builder.Build();
        var handler = host.Services.GetRequiredService<IExceptionHandler>();
        var context = new DefaultHttpContext
        {
            RequestServices = host.Services
        };
        context.Response.Body = new MemoryStream();

        const string sentinel = "sensitive exception detail";
        var handled = await handler.TryHandleAsync(
            context,
            new InvalidOperationException(sentinel),
            CancellationToken.None);
        context.Response.Body.Position = 0;
        using var reader = new StreamReader(context.Response.Body);
        var body = await reader.ReadToEndAsync();

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.Equal("no-store", context.Response.Headers.CacheControl);
        Assert.Equal("""{"status":"error"}""", body);
        Assert.DoesNotContain(sentinel, body, StringComparison.Ordinal);
    }

    private sealed class CountingHandler : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestCount++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        }
    }
}
