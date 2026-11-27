using NodaTime;

namespace SpikeTime.Web.Data;

public sealed record TaskDailyResult(bool IsActive, TimeSpan? TotalEffort, TimeSpan? DailyEffort);

public static class TaskDailyView
{
    public static TaskDailyResult Calculate(TaskItem task, DateOnly day, BrowserTimeZone zone, DateTimeOffset now)
    {
        if (task.StartedAt is not { } start)
            return new(false, null, null);

        var end = task.CompletedAt ?? now;
        var total = task.CompletedAt is null ? (TimeSpan?)null : end - start;
        if (end < start)
            return new(false, total, null);
        if (end == start)
        {
            var local = zone.ToLocal(start).Date;
            var matches = task.CompletedAt is not null &&
                local.Year == day.Year && local.Month == day.Month && local.Day == day.Day;
            return new(matches, total, matches ? TimeSpan.Zero : null);
        }

        var startInstant = Instant.FromDateTimeOffset(start);
        var endInstant = Instant.FromDateTimeOffset(end);
        var localDayStartTicks = day.ToDateTime(TimeOnly.MinValue).Ticks;
        var localDayEndTicks = localDayStartTicks + TimeSpan.TicksPerDay;
        long overlapTicks = 0;
        foreach (var interval in zone.Zone.GetZoneIntervals(new Interval(startInstant, endInstant)))
        {
            var intervalStart = interval.HasStart && interval.Start > startInstant ? interval.Start : startInstant;
            var intervalEnd = interval.HasEnd && interval.End < endInstant ? interval.End : endInstant;
            var offsetTicks = interval.WallOffset.ToTimeSpan().Ticks;
            var overlapStart = Math.Max(intervalStart.ToDateTimeUtc().Ticks, localDayStartTicks - offsetTicks);
            var overlapEnd = Math.Min(intervalEnd.ToDateTimeUtc().Ticks, localDayEndTicks - offsetTicks);
            if (overlapEnd > overlapStart)
                overlapTicks += overlapEnd - overlapStart;
        }

        var active = overlapTicks > 0;
        return new(active, total, task.CompletedAt is null || !active ? null : TimeSpan.FromTicks(overlapTicks));
    }
}
