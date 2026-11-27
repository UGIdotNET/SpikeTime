using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpikeTime.Web.Data;

namespace SpikeTime.Tests;

public class TaskServiceTests : IAsyncLifetime
{
    private readonly string databasePath = Path.Combine(Path.GetTempPath(), $"spiketime-service-{Guid.NewGuid():N}.db");
    private ServiceProvider services = null!;
    private IDbContextFactory<TaskDbContext> factory = null!;
    private TaskService service = null!;

    public async Task InitializeAsync()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Tasks"] = $"Data Source={databasePath};Pooling=False"
        }).Build();
        services = new ServiceCollection().AddLogging().AddTaskDatabase(configuration).BuildServiceProvider();
        factory = services.GetRequiredService<IDbContextFactory<TaskDbContext>>();
        service = new TaskService(factory);
        await using var context = await factory.CreateDbContextAsync();
        await context.Database.MigrateAsync();
    }

    [Theory]
    [InlineData("Dettagli")]
    [InlineData(null)]
    public async Task CreatedTaskIsPersistedAndCanBeRead(string? description)
    {
        var error = await Record.ExceptionAsync(() => service.CreateAsync("Titolo", description));
        Assert.Null(error);

        await using var freshContext = await factory.CreateDbContextAsync();
        var stored = await freshContext.Tasks.SingleAsync();
        Assert.True(stored.Id > 0);
        Assert.Equal("Titolo", stored.Title);
        Assert.Equal(description, stored.Description);
        Assert.Null(stored.StartedAt);
        Assert.Null(stored.CompletedAt);
        var listed = Assert.Single(await service.ListAsync());
        Assert.Equal(stored.Id, listed.Id);
        Assert.Equal("Titolo", listed.Title);
        Assert.Equal(description, listed.Description);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task MissingTitleIsRejectedWithoutSaving(string? title)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(title, "Dettagli"));
        await using var freshContext = await factory.CreateDbContextAsync();
        Assert.Empty(await freshContext.Tasks.ToListAsync());
    }

    [Fact]
    public async Task MultipleTasksCanStartAndOneCanCompleteWithServerTime()
    {
        await service.CreateAsync("Primo", null);
        await service.CreateAsync("Secondo", null);
        var tasks = await service.ListAsync();
        var clock = new TestTimeProvider { Now = DateTimeOffset.Parse("2026-11-20T12:00:00+02:00") };
        var lifecycle = new TaskService(factory, clock);

        await lifecycle.StartAsync(tasks[0].Id, tasks[0].Version);
        await lifecycle.StartAsync(tasks[1].Id, tasks[1].Version);
        clock.Now = clock.Now.AddHours(2);
        await lifecycle.CompleteAsync(tasks[0].Id, tasks[0].Version + 1);

        await using var fresh = await factory.CreateDbContextAsync();
        var first = await fresh.Tasks.SingleAsync(task => task.Id == tasks[0].Id);
        var second = await fresh.Tasks.SingleAsync(task => task.Id == tasks[1].Id);
        Assert.Equal(DateTimeOffset.Parse("2026-11-20T10:00:00Z"), first.StartedAt);
        Assert.Equal(DateTimeOffset.Parse("2026-11-20T12:00:00Z"), first.CompletedAt);
        Assert.Equal(TimeSpan.Zero, first.StartedAt!.Value.Offset);
        Assert.Equal(first.StartedAt, second.StartedAt);
        Assert.Null(second.CompletedAt);
    }

    [Fact]
    public async Task InvalidTransitionsDoNotAlterDates()
    {
        await service.CreateAsync("Task", null);
        var task = Assert.Single(await service.ListAsync());
        var clock = new TestTimeProvider { Now = DateTimeOffset.Parse("2026-11-20T10:00:00Z") };
        var lifecycle = new TaskService(factory, clock);
        await Assert.ThrowsAsync<InvalidOperationException>(() => lifecycle.CompleteAsync(task.Id, task.Version));
        await lifecycle.StartAsync(task.Id, task.Version);
        await Assert.ThrowsAsync<InvalidOperationException>(() => lifecycle.StartAsync(task.Id, task.Version + 1));
        clock.Now = clock.Now.AddHours(-1);
        await Assert.ThrowsAsync<InvalidOperationException>(() => lifecycle.CompleteAsync(task.Id, task.Version + 1));
        clock.Now = clock.Now.AddHours(2);
        await lifecycle.CompleteAsync(task.Id, task.Version + 1);
        await Assert.ThrowsAsync<InvalidOperationException>(() => lifecycle.CompleteAsync(task.Id, task.Version + 2));
        await Assert.ThrowsAsync<InvalidOperationException>(() => lifecycle.StartAsync(task.Id, task.Version + 2));

        var stored = Assert.Single(await service.ListAsync());
        Assert.Equal(DateTimeOffset.Parse("2026-11-20T10:00:00Z"), stored.StartedAt);
        Assert.Equal(DateTimeOffset.Parse("2026-11-20T11:00:00Z"), stored.CompletedAt);
        Assert.Equal(2, stored.Version);
    }

    [Fact]
    public async Task StaleLifecycleActionDoesNotOverwritePriorChange()
    {
        await service.CreateAsync("Task", null);
        var task = Assert.Single(await service.ListAsync());
        var lifecycle = new TaskService(factory, new TestTimeProvider { Now = DateTimeOffset.Parse("2026-11-20T10:00:00Z") });
        await lifecycle.StartAsync(task.Id, task.Version);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => lifecycle.StartAsync(task.Id, task.Version));
        var stored = Assert.Single(await service.ListAsync());
        Assert.Equal(DateTimeOffset.Parse("2026-11-20T10:00:00Z"), stored.StartedAt);
        Assert.Null(stored.CompletedAt);
    }

    [Fact]
    public async Task CorrectionsPreserveStateAndAllowEqualInstants()
    {
        await service.CreateAsync("Task", null);
        var task = Assert.Single(await service.ListAsync());
        var clock = new TestTimeProvider { Now = DateTimeOffset.Parse("2026-11-20T12:00:00Z") };
        var lifecycle = new TaskService(factory, clock);
        await lifecycle.StartAsync(task.Id, 0);
        var corrected = DateTimeOffset.Parse("2026-11-20T11:00:00+01:00");
        await lifecycle.CorrectAsync(task.Id, 1, corrected, null);
        clock.Now = clock.Now.AddHours(1);
        await lifecycle.CompleteAsync(task.Id, 2);
        await lifecycle.CorrectAsync(task.Id, 3, corrected, corrected);

        var stored = Assert.Single(await service.ListAsync());
        Assert.Equal(corrected.ToUniversalTime(), stored.StartedAt);
        Assert.Equal(corrected.ToUniversalTime(), stored.CompletedAt);
        Assert.Equal(TimeSpan.Zero, stored.StartedAt!.Value.Offset);
        Assert.Equal(4, stored.Version);
    }

    [Fact]
    public async Task InvalidAndStaleCorrectionsLeaveBothDatesUnchanged()
    {
        await service.CreateAsync("Task", null);
        var task = Assert.Single(await service.ListAsync());
        var now = DateTimeOffset.Parse("2026-11-20T12:00:00Z");
        var clock = new TestTimeProvider { Now = now };
        var lifecycle = new TaskService(factory, clock);
        await Assert.ThrowsAsync<InvalidOperationException>(() => lifecycle.CorrectAsync(task.Id, 0, now, null));
        await lifecycle.StartAsync(task.Id, 0);
        await Assert.ThrowsAsync<InvalidOperationException>(() => lifecycle.CorrectAsync(task.Id, 1, null, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => lifecycle.CorrectAsync(task.Id, 1, now, now));
        clock.Now = now.AddHours(1);
        await lifecycle.CompleteAsync(task.Id, 1);
        var end = clock.Now;
        await Assert.ThrowsAsync<InvalidOperationException>(() => lifecycle.CorrectAsync(task.Id, 2, null, end));
        await Assert.ThrowsAsync<InvalidOperationException>(() => lifecycle.CorrectAsync(task.Id, 2, now, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => lifecycle.CorrectAsync(task.Id, 2, end.AddMinutes(1), end));
        await Assert.ThrowsAsync<InvalidOperationException>(() => lifecycle.CorrectAsync(task.Id, 2, now, now.AddMinutes(-1)));
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => lifecycle.CorrectAsync(task.Id, 1, now.AddHours(-1), end));

        var stored = Assert.Single(await service.ListAsync());
        Assert.Equal(now, stored.StartedAt);
        Assert.Equal(end, stored.CompletedAt);
        Assert.Equal(2, stored.Version);
    }

    [Fact]
    public async Task FailedCorrectionSurfacesErrorAndDoesNotSave()
    {
        await service.CreateAsync("Task", null);
        var task = Assert.Single(await service.ListAsync());
        var clock = new TestTimeProvider { Now = DateTimeOffset.Parse("2026-11-20T12:00:00Z") };
        var lifecycle = new TaskService(factory, clock);
        await lifecycle.StartAsync(task.Id, 0);

        var options = new DbContextOptionsBuilder<TaskDbContext>()
            .UseSqlite($"Data Source={databasePath};Pooling=False")
            .AddInterceptors(new FailingSaveInterceptor()).Options;
        var failingService = new TaskService(new TestContextFactory(options), clock);
        await Assert.ThrowsAsync<IOException>(() => failingService.CorrectAsync(task.Id, 1, clock.Now.AddHours(-1), null));
        var stored = Assert.Single(await service.ListAsync());
        Assert.Equal(clock.Now, stored.StartedAt);
        Assert.Null(stored.CompletedAt);
        Assert.Equal(1, stored.Version);
    }

    private sealed class TestContextFactory(DbContextOptions<TaskDbContext> options) : IDbContextFactory<TaskDbContext>
    {
        public TaskDbContext CreateDbContext() => new(options);
    }

    private sealed class FailingSaveInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw new IOException("Salvataggio non riuscito.");
    }

    private sealed class TestTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }

    public async Task DisposeAsync()
    {
        await services.DisposeAsync();
        File.Delete(databasePath);
    }
}
