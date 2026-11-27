using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using SpikeTime.Web.Data;

namespace SpikeTime.Tests;

public class DatabaseStartupTests : IAsyncLifetime
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), $"spiketime-startup-{Guid.NewGuid():N}");
    private string DatabasePath => Path.Combine(directory, "tasks.db");
    private string ConnectionString => $"Data Source={DatabasePath};Pooling=False";

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(directory);
        var options = new DbContextOptionsBuilder<TaskDbContext>().UseSqlite(ConnectionString).Options;
        await using var context = new TaskDbContext(options);
        await context.Database.MigrateAsync();
        context.Tasks.Add(new TaskItem { Title = "Task esistente", Description = "Dati conservati" });
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task StartupPreservesDataWhenDatabaseAlreadyUpToDate()
    {
        using var factory = CreateFactory(ConnectionString);
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/");
        response.EnsureSuccessStatusCode();
        Assert.Contains("Task esistente", await response.Content.ReadAsStringAsync());

        var options = new DbContextOptionsBuilder<TaskDbContext>().UseSqlite(ConnectionString).Options;
        await using var context = new TaskDbContext(options);
        var task = Assert.Single(await context.Tasks.ToListAsync());
        Assert.Equal("Dati conservati", task.Description);
        Assert.Equal(2, (await context.Database.GetAppliedMigrationsAsync()).Count());
    }

    [Fact]
    public async Task StartupAppliesPendingMigrationWithoutLosingExistingTask()
    {
        using var factory = CreateFactory(ConnectionString, useTestMigration: true);
        using var client = factory.CreateClient();
        var response = await client.GetAsync("/");
        response.EnsureSuccessStatusCode();

        await using var connection = new SqliteConnection(ConnectionString);
        await connection.OpenAsync();
        await using var history = connection.CreateCommand();
        history.CommandText = "SELECT COUNT(*) FROM __EFMigrationsHistory WHERE MigrationId = '20990101000000_TestAddColumn'";
        Assert.Equal(1L, (long)(await history.ExecuteScalarAsync())!);
        await using var task = connection.CreateCommand();
        task.CommandText = "SELECT Title, Description, StartupProbe FROM Tasks";
        await using var reader = await task.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal("Task esistente", reader.GetString(0));
        Assert.Equal("Dati conservati", reader.GetString(1));
        Assert.True(reader.IsDBNull(2));
    }

    [Fact]
    public void StartupFailsAndLogsWhenDatabaseCannotBeOpened()
    {
        var logs = new ConcurrentQueue<string>();
        var inaccessible = $"Data Source={Path.Combine(directory, "missing", "tasks.db")};Pooling=False";
        using var factory = CreateFactory(inaccessible, logs: logs);
        var error = Record.Exception(() => { using var client = factory.CreateClient(); });

        Assert.NotNull(error);
        Assert.Contains(logs, entry => entry.Contains("migrazion", StringComparison.OrdinalIgnoreCase));
    }

    private static WebApplicationFactory<Program> CreateFactory(
        string connectionString,
        bool useTestMigration = false,
        ConcurrentQueue<string>? logs = null)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IDbContextFactory<TaskDbContext>>();
                services.RemoveAll<DbContextOptions<TaskDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TaskDbContext>>();
                services.AddDbContextFactory<TaskDbContext>(options =>
                {
                    options.UseSqlite(connectionString, sqlite =>
                    {
                        if (useTestMigration)
                            sqlite.MigrationsAssembly(typeof(TestAddColumnMigration).Assembly.GetName().Name);
                    });
                    if (useTestMigration)
                        options.ConfigureWarnings(warnings => warnings.Ignore(RelationalEventId.PendingModelChangesWarning));
                });
                if (logs is not null)
                    services.AddLogging(logging => logging.AddProvider(new CaptureLoggerProvider(logs)));
            });
        });
    }

    public Task DisposeAsync()
    {
        Directory.Delete(directory, recursive: true);
        return Task.CompletedTask;
    }
}

[DbContext(typeof(TaskDbContext))]
[Migration("20990101000000_TestAddColumn")]
public sealed class TestAddColumnMigration : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<string>("StartupProbe", "Tasks", nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn("StartupProbe", "Tasks");
}

internal sealed class CaptureLoggerProvider(ConcurrentQueue<string> entries) : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new CaptureLogger(entries);
    public void Dispose() { }

    private sealed class CaptureLogger(ConcurrentQueue<string> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => entries.Enqueue(formatter(state, exception));
    }
}
