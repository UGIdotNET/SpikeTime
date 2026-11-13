namespace SpikeTime.Application.Availability;

public interface IStorageAvailabilityProbe
{
    Task<AvailabilityResult> ProbeAsync(CancellationToken cancellationToken);
}
