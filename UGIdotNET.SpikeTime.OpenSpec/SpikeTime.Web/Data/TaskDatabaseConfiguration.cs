using Microsoft.EntityFrameworkCore;

namespace SpikeTime.Web.Data;

public static class TaskDatabaseConfiguration
{
    public static IServiceCollection AddTaskDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Tasks")
            ?? throw new InvalidOperationException("Connection string 'Tasks' is required.");
        return services.AddDbContextFactory<TaskDbContext>(options => options.UseSqlite(connectionString));
    }
}
