using SpikeTime.Application.Availability;

namespace SpikeTime.UnitTests;

public sealed class AvailabilityUseCaseTests
{
    [Fact]
    public async Task ReturnsAvailableWhenConfiguredStorageProbeSucceeds()
    {
        var probe = new StubProbe(AvailabilityResult.Available());
        var useCase = new CheckAvailability(probe);

        var result = await useCase.ExecuteAsync(CancellationToken.None);

        Assert.Equal(AvailabilityStatus.Available, result.Status);
        Assert.Null(result.FailureCategory);
        Assert.Null(result.SqlErrorNumber);
        Assert.Equal(1, probe.CallCount);
    }

    [Fact]
    public async Task PreservesSanitizedStorageFailureAndNumericSqlCode()
    {
        var probe = new StubProbe(
            AvailabilityResult.Unavailable(StorageFailureCategory.StorageRejected, 18456));
        var useCase = new CheckAvailability(probe);

        var result = await useCase.ExecuteAsync(CancellationToken.None);

        Assert.Equal(AvailabilityStatus.Unavailable, result.Status);
        Assert.Equal(StorageFailureCategory.StorageRejected, result.FailureCategory);
        Assert.Equal(18456, result.SqlErrorNumber);
    }

    [Fact]
    public async Task PropagatesCallerCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var useCase = new CheckAvailability(new StubProbe(
            token => Task.FromCanceled<AvailabilityResult>(token)));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => useCase.ExecuteAsync(cancellation.Token));
    }

    private sealed class StubProbe(
        Func<CancellationToken, Task<AvailabilityResult>> check) : IStorageAvailabilityProbe
    {
        public StubProbe(AvailabilityResult result)
            : this(_ => Task.FromResult(result))
        {
        }

        public int CallCount { get; private set; }

        public async Task<AvailabilityResult> ProbeAsync(CancellationToken cancellationToken)
        {
            CallCount++;
            return await check(cancellationToken);
        }
    }
}
