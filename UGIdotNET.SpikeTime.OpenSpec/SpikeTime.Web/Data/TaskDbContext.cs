using Microsoft.EntityFrameworkCore;

namespace SpikeTime.Web.Data;

public sealed class TaskDbContext(DbContextOptions<TaskDbContext> options) : DbContext(options)
{
    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TaskItem>()
            .Property(task => task.Version)
            .HasDefaultValue(0L)
            .IsConcurrencyToken();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        UpdateVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        UpdateVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void UpdateVersions()
    {
        foreach (var entry in ChangeTracker.Entries<TaskItem>().Where(entry => entry.State == EntityState.Modified))
        {
            entry.Property(task => task.Version).CurrentValue =
                checked(entry.Property(task => task.Version).OriginalValue + 1);
        }
    }
}
