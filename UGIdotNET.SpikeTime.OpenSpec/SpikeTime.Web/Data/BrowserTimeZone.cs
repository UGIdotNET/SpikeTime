using NodaTime;

namespace SpikeTime.Web.Data;

public sealed class BrowserTimeZone
{
    internal DateTimeZone Zone { get; }

    private BrowserTimeZone(DateTimeZone zone) => Zone = zone;

    public static BrowserTimeZone Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new InvalidOperationException("Il fuso del browser non è disponibile.");
        var zone = DateTimeZoneProviders.Tzdb.GetZoneOrNull(id)
            ?? throw new InvalidOperationException("Il fuso del browser non è disponibile.");
        return new BrowserTimeZone(zone);
    }

    public IReadOnlyList<TimeSpan> GetOffsets(DateTime local)
    {
        var mapping = Zone.MapLocal(LocalDateTime.FromDateTime(local));
        if (mapping.Count == 0)
            throw new InvalidOperationException("L'ora locale non esiste nel fuso del browser.");
        return mapping.Count == 2
            ? [mapping.EarlyInterval.WallOffset.ToTimeSpan(), mapping.LateInterval.WallOffset.ToTimeSpan()]
            : [mapping.First().Offset.ToTimeSpan()];
    }

    public IReadOnlyList<TimeSpan> GetAmbiguousOffsets(DateTime local)
    {
        var mapping = Zone.MapLocal(LocalDateTime.FromDateTime(local));
        return mapping.Count == 2
            ? [mapping.EarlyInterval.WallOffset.ToTimeSpan(), mapping.LateInterval.WallOffset.ToTimeSpan()]
            : [];
    }

    public DateTimeOffset ToInstant(DateTime local, TimeSpan? offset)
    {
        var offsets = GetOffsets(local);
        if (offset is null && offsets.Count != 1)
            throw new InvalidOperationException("Selezionare l'occorrenza dell'ora ambigua.");
        var selected = offset ?? offsets[0];
        if (!offsets.Contains(selected))
            throw new InvalidOperationException("L'occorrenza selezionata non è valida.");
        return LocalDateTime.FromDateTime(local).WithOffset(Offset.FromTimeSpan(selected))
            .ToInstant().ToDateTimeOffset();
    }

    public ZonedDateTime ToLocal(DateTimeOffset instant) => Instant.FromDateTimeOffset(instant).InZone(Zone);
}
