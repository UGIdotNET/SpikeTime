using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

var builder = DistributedApplication.CreateBuilder(args);

var testRunId = builder.Configuration["Infrastructure:TestRunId"];
if (testRunId is not null && !IsValidTestRunId(testRunId))
{
    throw new DistributedApplicationException(
        "Configuration key 'Infrastructure:TestRunId' must contain 1-32 lowercase letters, digits, or hyphens.");
}

var sql = builder.AddSqlServer("sql")
    .WithImageTag("2022-latest")
    .WithLifetime(ContainerLifetime.Session)
    .WithDataVolume(testRunId is null ? null : $"spiketime-tests-{testRunId}");

var databaseName = testRunId is null ? "spiketime" : $"spiketime_test_{testRunId}";
var database = sql.AddDatabase("spiketime", databaseName);

var api = builder.AddProject<Projects.SpikeTime_Api>("api")
    .WithReference(database)
    .WaitFor(database)
    .WithHttpHealthCheck("/health", endpointName: "http");

builder.AddProject<Projects.SpikeTime_Web>("web")
    .WithReference(api)
    .WithHttpHealthCheck("/health", endpointName: "http")
    .WithExternalHttpEndpoints();

builder.Build().Run();

static bool IsValidTestRunId(string value) =>
    value.Length is >= 1 and <= 32
    && value.All(static character =>
        character is >= 'a' and <= 'z'
            or >= '0' and <= '9'
            or '-');
