using System.Diagnostics;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;

namespace SpikeTime.AcceptanceTests.Fixtures;

public sealed class PersistenceFixture : IAsyncLifetime
{
    private DistributedAppFixture? _application;
    private string? _connectionString;

    public Guid ProbeId { get; } = Guid.NewGuid();

    public string Payload { get; } =
        Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    public async Task InitializeAsync()
    {
        _application = new DistributedAppFixture();
        await _application.InitializeAsync();
        _connectionString = await _application.GetConnectionStringAsync("spiketime");
        await ExecuteAsync(
            """
            IF OBJECT_ID(N'verification.PersistenceProbe', N'U') IS NULL
            BEGIN
                EXEC(N'CREATE SCHEMA verification');
                CREATE TABLE verification.PersistenceProbe
                (
                    ProbeId uniqueidentifier NOT NULL PRIMARY KEY,
                    Payload nvarchar(128) NOT NULL
                );
            END;
            INSERT INTO verification.PersistenceProbe (ProbeId, Payload)
            VALUES (@ProbeId, @Payload);
            """,
            includeProbe: true);
    }

    public async Task RestartAsync()
    {
        await Application.RestartAsync();
        _connectionString = await Application.GetConnectionStringAsync("spiketime");
        await Application.WaitForAllHealthyAsync();
    }

    public async Task<(Guid ProbeId, string Payload)> ReadProbeAsync()
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT ProbeId, Payload FROM verification.PersistenceProbe WHERE ProbeId = @ProbeId";
        command.Parameters.AddWithValue("@ProbeId", ProbeId);

        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        var result = (reader.GetGuid(0), reader.GetString(1));
        Assert.False(await reader.ReadAsync());
        return result;
    }

    public async Task CheckApiReadinessAsync()
    {
        using var client = Application.CreateHttpClient("api");
        using var response = await client.GetAsync("/health");
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }

    public async Task DisposeAsync()
    {
        if (_application is not null)
        {
            await _application.DisposeAsync();
            await RemoveOwnedVolumeAsync(_application.RunId);
            _application = null;
        }
    }

    private DistributedAppFixture Application =>
        _application ?? throw new InvalidOperationException("The persistence fixture is not initialized.");

    private async Task ExecuteAsync(string commandText, bool includeProbe)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = commandText;
        if (includeProbe)
        {
            command.Parameters.AddWithValue("@ProbeId", ProbeId);
            command.Parameters.AddWithValue("@Payload", Payload);
        }

        await command.ExecuteNonQueryAsync();
    }

    private async Task<SqlConnection> OpenConnectionAsync()
    {
        var connection = new SqlConnection(
            _connectionString
                ?? throw new InvalidOperationException("The SQL connection is not initialized."));
        try
        {
            await connection.OpenAsync();
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private static async Task RemoveOwnedVolumeAsync(string runId)
    {
        var volumeName = $"spiketime-tests-{runId}";
        using var inspect = StartDocker("volume", "inspect", "--format", "{{.Name}}", volumeName);
        await inspect.WaitForExitAsync();
        if (inspect.ExitCode != 0)
        {
            return;
        }

        using var remove = StartDocker("volume", "rm", volumeName);
        await remove.WaitForExitAsync();
        if (remove.ExitCode != 0)
        {
            throw new InvalidOperationException("The fixture-owned persistence volume could not be removed.");
        }
    }

    private static Process StartDocker(params string[] arguments)
    {
        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "docker",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        foreach (var argument in arguments)
        {
            process.StartInfo.ArgumentList.Add(argument);
        }

        if (!process.Start())
        {
            process.Dispose();
            throw new InvalidOperationException("The Docker CLI could not start for fixture cleanup.");
        }

        return process;
    }
}
