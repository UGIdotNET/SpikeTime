using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using System.Security.Cryptography;

namespace SpikeTime.AcceptanceTests.Fixtures;

public sealed class ResourceGraphTests
{
    private static readonly string[] RequiredResources = ["sql", "spiketime", "api", "web"];

    [Fact]
    public async Task AppHostDeclaresSqlDatabaseApiAndWebResources()
    {
        using var builder = await CreateBuilderAsync("graph-resources");

        var resources = builder.Resources.Select(resource => resource.Name).ToHashSet();
        Assert.All(RequiredResources, resourceName => Assert.Contains(resourceName, resources));
    }

    [Fact]
    public async Task SqlResourceUsesSessionLifetimeAndDurableVolume()
    {
        using var builder = await CreateBuilderAsync("graph-storage");
        var sql = Assert.Single(builder.Resources, resource => resource.Name == "sql");
        var lifetime = Assert.Single(sql.Annotations.OfType<ContainerLifetimeAnnotation>());
        var image = Assert.Single(sql.Annotations.OfType<ContainerImageAnnotation>());

        Assert.Equal(ContainerLifetime.Session, lifetime.Lifetime);
        Assert.Equal("2022-latest", image.Tag);
        Assert.Contains(sql.Annotations.OfType<ContainerMountAnnotation>(),
            mount => mount.Type == ContainerMountType.Volume
                && mount.Source == "spiketime-tests-graph-storage");
    }

    [Fact]
    public async Task OnlyApiWaitsForItsDatabase()
    {
        using var builder = await CreateBuilderAsync("graph-waits");
        var database = Assert.Single(builder.Resources, resource => resource.Name == "spiketime");
        var api = Assert.Single(builder.Resources, resource => resource.Name == "api");
        var web = Assert.Single(builder.Resources, resource => resource.Name == "web");

        Assert.Contains(api.Annotations.OfType<ResourceRelationshipAnnotation>(),
            reference => reference.Type == "Reference"
                && ReferenceEquals(reference.Resource, database));
        Assert.Contains(web.Annotations.OfType<ResourceRelationshipAnnotation>(),
            reference => reference.Type == "Reference"
                && reference.Resource.Name == "api");
        Assert.Contains(api.Annotations.OfType<WaitAnnotation>(),
            wait => ReferenceEquals(wait.Resource, database));
        Assert.DoesNotContain(web.Annotations.OfType<WaitAnnotation>(),
            wait => wait.Resource.Name is "api" or "spiketime");
    }

    [Theory]
    [InlineData("api")]
    [InlineData("web")]
    public async Task ApiAndWebReadinessUseHttpHealthChecks(string resourceName)
    {
        using var builder = await CreateBuilderAsync("graph-health-checks");
        var resource = Assert.Single(builder.Resources, item => item.Name == resourceName);

        Assert.Single(resource.Annotations.OfType<HealthCheckAnnotation>());
    }

    [Theory]
    [InlineData("a")]
    [InlineData("abcdefghijklmnopqrstuvwxyz123456")]
    [InlineData("test-run-7")]
    public async Task ValidTestRunIdentityIsAccepted(string runId)
    {
        using var builder = await CreateBuilderAsync(runId);

        var resources = builder.Resources.Select(resource => resource.Name).ToHashSet();
        Assert.All(RequiredResources, resourceName => Assert.Contains(resourceName, resources));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Uppercase")]
    [InlineData("contains_underscore")]
    [InlineData("contains spaces")]
    [InlineData("abcdefghijklmnopqrstuvwxyz1234567")]
    public async Task InvalidTestRunIdentityIsRejected(string runId)
    {
        var exception = await Assert.ThrowsAsync<DistributedApplicationException>(
            async () =>
            {
                using var _ = await DistributedApplicationTestingBuilder
                    .CreateAsync<Projects.SpikeTime_AppHost>(
                    [
                        "--environment=Testing",
                        $"Infrastructure:TestRunId={runId}",
                        $"Parameters:sql-password={CreateTestPassword()}"
                    ]);
            });

        Assert.Contains("Infrastructure:TestRunId", exception.Message, StringComparison.Ordinal);
        if (runId.Length > 0)
        {
            Assert.DoesNotContain(runId, exception.Message, StringComparison.Ordinal);
        }
    }

    private static Task<IDistributedApplicationTestingBuilder> CreateBuilderAsync(string runId) =>
        DistributedApplicationTestingBuilder.CreateAsync<Projects.SpikeTime_AppHost>(
        [
            "--environment=Testing",
            $"Infrastructure:TestRunId={runId}",
            $"Parameters:sql-password={CreateTestPassword()}"
        ]);

    private static string CreateTestPassword() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(36)) + "aA1!";
}
