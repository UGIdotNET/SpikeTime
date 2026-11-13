namespace SpikeTime.Application.Availability;

public enum AvailabilityStatus
{
    Available,
    Unavailable
}

public enum StorageFailureCategory
{
    StorageUnreachable,
    StorageRejected,
    StorageTimeout
}

public sealed record AvailabilityResult(
    AvailabilityStatus Status,
    StorageFailureCategory? FailureCategory,
    int? SqlErrorNumber)
{
    public static AvailabilityResult Available() =>
        new(AvailabilityStatus.Available, null, null);

    public static AvailabilityResult Unavailable(
        StorageFailureCategory failureCategory,
        int? sqlErrorNumber = null) =>
        new(AvailabilityStatus.Unavailable, failureCategory, sqlErrorNumber);
}
