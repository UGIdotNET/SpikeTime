using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SpikeTime.Web.Data;

namespace SpikeTime.Tests;

public class TaskDatabaseConfigurationTests
{
    [Fact]
    public async Task ConfiguredFactoryConnectsToConfiguredSqliteDatabase()
    {
        var databasePath = Path.GetTempFileName();
        try
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Tasks"] = $"Data Source={databasePath};Pooling=False"
                }).Build();
            await using var services = new ServiceCollection()
                .AddLogging()
                .AddTaskDatabase(configuration)
                .BuildServiceProvider();
            var factory = services.GetRequiredService<IDbContextFactory<TaskDbContext>>();
            await using var context = await factory.CreateDbContextAsync();

            await context.Database.OpenConnectionAsync();

            Assert.Equal(databasePath, context.Database.GetDbConnection().DataSource);
            Assert.True(await context.Database.CanConnectAsync());
        }
        finally
        {
            File.Delete(databasePath);
        }
    }
}
