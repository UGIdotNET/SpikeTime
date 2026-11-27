using Microsoft.EntityFrameworkCore;

namespace SpikeTime.Web.Data;

public sealed class TaskService(IDbContextFactory<TaskDbContext> contextFactory, TimeProvider? timeProvider = null)
{
    public async Task CorrectAsync(int id, long version, DateTimeOffset? startedAt, DateTimeOffset? completedAt)
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        var task = await GetCurrentTaskAsync(context, id, version);
        var now = (timeProvider ?? TimeProvider.System).GetUtcNow().ToUniversalTime();
        if (task.StartedAt is null || startedAt is null ||
            (task.CompletedAt is null) != (completedAt is null) ||
            startedAt > now || completedAt > now || completedAt < startedAt)
            throw new InvalidOperationException("Le date inserite non sono valide per il task.");

        task.StartedAt = startedAt.Value.ToUniversalTime();
        task.CompletedAt = completedAt?.ToUniversalTime();
        await context.SaveChangesAsync();
    }

    public async Task StartAsync(int id, long version)
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        var task = await GetCurrentTaskAsync(context, id, version);
        if (task.StartedAt is not null || task.CompletedAt is not null)
            throw new InvalidOperationException("Il task è già stato preso in carico.");

        task.StartedAt = (timeProvider ?? TimeProvider.System).GetUtcNow().ToUniversalTime();
        await context.SaveChangesAsync();
    }

    public async Task CompleteAsync(int id, long version)
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        var task = await GetCurrentTaskAsync(context, id, version);
        var now = (timeProvider ?? TimeProvider.System).GetUtcNow().ToUniversalTime();
        if (task.StartedAt is null || task.CompletedAt is not null || now < task.StartedAt)
            throw new InvalidOperationException("Il task non può essere completato.");

        task.CompletedAt = now;
        await context.SaveChangesAsync();
    }

    private static async Task<TaskItem> GetCurrentTaskAsync(TaskDbContext context, int id, long version)
    {
        var task = await context.Tasks.SingleOrDefaultAsync(task => task.Id == id)
            ?? throw new InvalidOperationException("Il task non esiste.");
        if (task.Version != version)
            throw new DbUpdateConcurrencyException("Il task è stato modificato da un'altra sessione.");
        return task;
    }

    public async Task CreateAsync(string? title, string? description)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Il titolo è obbligatorio.", nameof(title));

        await using var context = await contextFactory.CreateDbContextAsync();
        context.Tasks.Add(new TaskItem { Title = title, Description = description });
        await context.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<TaskItem>> ListAsync()
    {
        await using var context = await contextFactory.CreateDbContextAsync();
        return await context.Tasks.AsNoTracking().OrderByDescending(task => task.Id).ToListAsync();
    }
}
