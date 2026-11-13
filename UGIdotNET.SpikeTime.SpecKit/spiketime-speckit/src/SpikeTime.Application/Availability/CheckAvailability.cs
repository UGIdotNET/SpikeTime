namespace SpikeTime.Application.Availability;

public sealed class CheckAvailability(IStorageAvailabilityProbe probe)
{
    public Task<AvailabilityResult> ExecuteAsync(CancellationToken cancellationToken) =>
        probe.ProbeAsync(cancellationToken);
}
