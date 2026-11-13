using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SpikeTime.AcceptanceTests.Fixtures;
using SpikeTime.Application.Availability;
using SpikeTime.Infrastructure;
using SpikeTime.Infrastructure.Availability;

namespace SpikeTime.AcceptanceTests.Connectivity;

[Collection(DistributedAppCollection.Name)]
public sealed class StatusContractTests(DistributedAppFixture fixture)
{
    [Theory]
    [InlineData("api", "/health", HttpStatusCode.OK, "available")]
    [InlineData("api", "/alive", HttpStatusCode.OK, "alive")]
    [InlineData("web", "/health", HttpStatusCode.OK, "available")]
    [InlineData("web", "/alive", HttpStatusCode.OK, "alive")]
    [Trait("Story", "US1")]
    public async Task StatusEndpointsMatchTheAnonymousContract(
        string resource,
        string path,
        HttpStatusCode expectedStatus,
        string expectedBodyStatus)
    {
        await fixture.WaitForProcessUpAsync(resource, TimeSpan.FromSeconds(30));
        using var client = fixture.CreateHttpClient(resource);
        using var response = await client.GetAsync(path);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using var json = JsonDocument.Parse(body);
        var properties = json.RootElement.EnumerateObject().ToArray();
        Assert.Collection(properties, property =>
        {
            Assert.Equal("status", property.Name);
            Assert.Equal(JsonValueKind.String, property.Value.ValueKind);
            Assert.Equal(expectedBodyStatus, property.Value.GetString());
        });

        var contract = LoadContract();
        Assert.Contains(expectedBodyStatus, contract);
    }

    [Fact]
    [Trait("Story", "US1")]
    public async Task MissingConfiguredCatalogIsUnavailableWhileSqlServerResponds()
    {
        var connectionString = await fixture.GetConnectionStringAsync("spiketime");
        var configuredDatabase = new SqlConnectionStringBuilder(connectionString);
        var serverConnection = new SqlConnectionStringBuilder(connectionString)
        {
            InitialCatalog = "master"
        };
        await using (var connection = new SqlConnection(serverConnection.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1";
            Assert.Equal(1, await command.ExecuteScalarAsync());
        }

        configuredDatabase.InitialCatalog = $"missing_{fixture.RunId}";
        var probe = new SqlStorageAvailabilityProbe(
            configuredDatabase.ConnectionString,
            NullLogger<SqlStorageAvailabilityProbe>.Instance);
        var result = await probe.ProbeAsync(CancellationToken.None);

        Assert.Equal(AvailabilityStatus.Unavailable, result.Status);
        Assert.NotNull(result.FailureCategory);
    }

    [Fact]
    [Trait("Story", "US1")]
    public async Task SqlProbePropagatesCallerCancellation()
    {
        var probe = new SqlStorageAvailabilityProbe(
            "Server=127.0.0.1,1;Database=spiketime;User Id=test;Password=test",
            NullLogger<SqlStorageAvailabilityProbe>.Instance);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => probe.ProbeAsync(cancellation.Token));
    }

    [Fact]
    [Trait("Story", "US1")]
    public void MissingSqlConfigurationFailsWithAKeyOnlyDiagnostic()
    {
        var configuration = new ConfigurationBuilder().Build();
        var exception = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().AddInfrastructure(configuration));

        Assert.Contains("ConnectionStrings:spiketime", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("Password", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static string LoadContract()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null
            && !Directory.Exists(Path.Combine(directory.FullName, "specs")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return File.ReadAllText(Path.Combine(
            directory!.FullName,
            "specs",
            "001-apphost-infrastructure",
            "contracts",
            "availability.openapi.json"));
    }
}
