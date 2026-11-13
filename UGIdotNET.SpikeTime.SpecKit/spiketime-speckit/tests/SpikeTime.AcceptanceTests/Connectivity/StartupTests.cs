using System.Diagnostics;
using System.Net;
using SpikeTime.AcceptanceTests.Fixtures;

namespace SpikeTime.AcceptanceTests.Connectivity;

[Collection(DistributedAppCollection.Name)]
public sealed class StartupTests(DistributedAppFixture fixture)
{
    [Fact]
    [Trait("Story", "US1")]
    public async Task CompleteReadinessChainStartsWithinFiveMinutes()
    {
        var timer = Stopwatch.StartNew();
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(5));

        await fixture.WaitForAllHealthyAsync(deadline.Token);

        Assert.True(timer.Elapsed < TimeSpan.FromMinutes(5));
        using var api = fixture.CreateHttpClient("api");
        using var web = fixture.CreateHttpClient("web");
        using var apiResponse = await api.GetAsync("/health", deadline.Token);
        using var webResponse = await web.GetAsync("/health", deadline.Token);

        Assert.Equal(HttpStatusCode.OK, apiResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, webResponse.StatusCode);
        Assert.True(Uri.TryCreate(fixture.GetEndpoint("api"), UriKind.Absolute, out _));
        Assert.True(Uri.TryCreate(fixture.GetEndpoint("web"), UriKind.Absolute, out _));
        Assert.True(await fixture.HasConnectionStringAsync("spiketime", deadline.Token));
    }
}
