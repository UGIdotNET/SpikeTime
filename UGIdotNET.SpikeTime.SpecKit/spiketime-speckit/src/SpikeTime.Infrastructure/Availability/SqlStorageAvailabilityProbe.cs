using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using SpikeTime.Application.Availability;

namespace SpikeTime.Infrastructure.Availability;

public sealed class SqlStorageAvailabilityProbe(
    string connectionString,
    ILogger<SqlStorageAvailabilityProbe> logger) : IStorageAvailabilityProbe
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(2);
    private static readonly EventId StorageFailureEvent = new(5300, "StorageAvailabilityFailure");

    public async Task<AvailabilityResult> ProbeAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ProbeTimeout);

        try
        {
            await using var connection = new SqlConnection(connectionString);
            await connection.OpenAsync(timeout.Token);
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT 1";
            var result = await command.ExecuteScalarAsync(timeout.Token);

            if (result is int value && value == 1)
            {
                return AvailabilityResult.Available();
            }

            return LogUnavailable(StorageFailureCategory.StorageRejected);
        }
        catch (SqlException exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var category = exception.Number switch
            {
                -2 => StorageFailureCategory.StorageTimeout,
                18456 or 4060 or 916 => StorageFailureCategory.StorageRejected,
                _ => StorageFailureCategory.StorageUnreachable
            };
            return LogUnavailable(category, exception.Number);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            return LogUnavailable(StorageFailureCategory.StorageTimeout);
        }
    }

    private AvailabilityResult LogUnavailable(
        StorageFailureCategory category,
        int? sqlErrorNumber = null)
    {
        logger.LogWarning(
            StorageFailureEvent,
            "Dependency storage is unavailable. Category: {Category}; SQL error number: {SqlErrorNumber}.",
            category,
            sqlErrorNumber);
        return AvailabilityResult.Unavailable(category, sqlErrorNumber);
    }
}
