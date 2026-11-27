using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SpikeTime.Web.Data;

namespace SpikeTime.Tests;

public class TaskConcurrencyTests : IAsyncLifetime
{
    private readonly string databasePath = Path.Combine(Path.GetTempPath(), $"spiketime-concurrency-{Guid.NewGuid():N}.db");
    private DbContextOptions<TaskDbContext> Options =>
        new DbContextOptionsBuilder<TaskDbContext>().UseSqlite($"Data Source={databasePath};Pooling=False").Options;

    [Fact]
    public async Task MigrationPreservesExistingTaskAndAddsInitialVersion()
    {
        await using (var oldContext = new TaskDbContext(Options))
        {
            await oldContext.GetService<IMigrator>().MigrateAsync("20261127180817_InitialCreate");
            await oldContext.Database.ExecuteSqlRawAsync(
                "INSERT INTO Tasks (Title, Description, StartedAt, CompletedAt) VALUES ('Esistente', 'Dettagli', '2026-11-20 10:00:00+02:00', '2026-11-20 12:00:00+02:00')");
        }

        await using var context = new TaskDbContext(Options);
        await context.Database.MigrateAsync();
        var stored = await context.Tasks.SingleAsync();
        Assert.Equal("Esistente", stored.Title);
        Assert.Equal("Dettagli", stored.Description);
        Assert.Equal(DateTimeOffset.Parse("2026-11-20T10:00:00+02:00"), stored.StartedAt);
        Assert.Equal(DateTimeOffset.Parse("2026-11-20T12:00:00+02:00"), stored.CompletedAt);
        Assert.Equal(0L, context.Entry(stored).Property<long>("Version").CurrentValue);
        Assert.Equal(2, (await context.Database.GetAppliedMigrationsAsync()).Count());
    }

    [Fact]
    public async Task StaleSessionCannotOverwriteAnEarlierUpdate()
    {
        await using (var seed = new TaskDbContext(Options))
        {
            await seed.Database.MigrateAsync();
            seed.Tasks.Add(new TaskItem { Title = "Concorrente" });
            await seed.SaveChangesAsync();
        }

        await using var first = new TaskDbContext(Options);
        await using var second = new TaskDbContext(Options);
        var firstCopy = await first.Tasks.SingleAsync();
        var staleCopy = await second.Tasks.SingleAsync();
        var firstInstant = DateTimeOffset.Parse("2026-11-20T10:00:00Z");
        firstCopy.StartedAt = firstInstant;
        await first.SaveChangesAsync();
        staleCopy.StartedAt = firstInstant.AddHours(1);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync());

        await using var verify = new TaskDbContext(Options);
        var stored = await verify.Tasks.SingleAsync();
        Assert.Equal(firstInstant, stored.StartedAt);
        Assert.Equal(1L, verify.Entry(stored).Property<long>("Version").CurrentValue);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        File.Delete(databasePath);
        return Task.CompletedTask;
    }
}
