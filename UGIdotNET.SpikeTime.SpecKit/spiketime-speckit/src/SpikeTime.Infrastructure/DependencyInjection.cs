using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SpikeTime.Application.Availability;
using SpikeTime.Infrastructure.Availability;

namespace SpikeTime.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("spiketime");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Missing required configuration key 'ConnectionStrings:spiketime'. "
                + "Start the API through its AppHost database reference.");
        }

        services.AddSingleton<IStorageAvailabilityProbe>(serviceProvider =>
            new SqlStorageAvailabilityProbe(
                connectionString,
                serviceProvider.GetRequiredService<ILogger<SqlStorageAvailabilityProbe>>()));

        return services;
    }
}
