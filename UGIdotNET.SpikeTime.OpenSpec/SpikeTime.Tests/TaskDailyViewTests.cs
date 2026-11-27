using SpikeTime.Web.Data;

namespace SpikeTime.Tests;

public class TaskDailyViewTests
{
    private static TaskItem Completed(string start, string end) => new()
    {
        Title = "Task",
        StartedAt = DateTimeOffset.Parse(start),
        CompletedAt = DateTimeOffset.Parse(end)
    };

    [Fact]
    public void CompletedTaskIsSplitAcrossDaysWithoutLosingTotal()
    {
        var task = Completed("2024-01-01T22:00:00+02:00", "2024-01-02T03:00:00+02:00");
        var zone = BrowserTimeZone.Find("Europe/Rome");
        var now = DateTimeOffset.Parse("2024-01-03T00:00:00Z");
        var first = TaskDailyView.Calculate(task, new DateOnly(2024, 1, 1), zone, now);
        var second = TaskDailyView.Calculate(task, new DateOnly(2024, 1, 2), zone, now);
        Assert.True(first.IsActive);
        Assert.True(second.IsActive);
        Assert.Equal(TimeSpan.FromHours(5), first.TotalEffort);
        Assert.Equal(TimeSpan.FromHours(3), first.DailyEffort);
        Assert.Equal(TimeSpan.FromHours(2), second.DailyEffort);
    }

    [Fact]
    public void EndAtMidnightIsExcludedButZeroLengthAppearsOnItsDay()
    {
        var zone = BrowserTimeZone.Find("UTC");
        var now = DateTimeOffset.Parse("2024-01-03T00:00:00Z");
        var ended = Completed("2024-01-01T23:00:00Z", "2024-01-02T00:00:00Z");
        var zero = Completed("2024-01-02T00:00:00Z", "2024-01-02T00:00:00Z");
        Assert.False(TaskDailyView.Calculate(ended, new DateOnly(2024, 1, 2), zone, now).IsActive);
        var result = TaskDailyView.Calculate(zero, new DateOnly(2024, 1, 2), zone, now);
        Assert.True(result.IsActive);
        Assert.Equal(TimeSpan.Zero, result.TotalEffort);
        Assert.Equal(TimeSpan.Zero, result.DailyEffort);
    }

    [Fact]
    public void OpenTaskHasNoEffortAndEndsAtCurrentTimeForFiltering()
    {
        var zone = BrowserTimeZone.Find("UTC");
        var task = new TaskItem { Title = "Open", StartedAt = DateTimeOffset.Parse("2024-01-01T23:00:00Z") };
        var now = DateTimeOffset.Parse("2024-01-02T01:00:00Z");
        var active = TaskDailyView.Calculate(task, new DateOnly(2024, 1, 2), zone, now);
        Assert.True(active.IsActive);
        Assert.Null(active.TotalEffort);
        Assert.Null(active.DailyEffort);
        Assert.False(TaskDailyView.Calculate(task, new DateOnly(2024, 1, 3), zone, now).IsActive);
        Assert.False(TaskDailyView.Calculate(new TaskItem { Title = "Not started" }, new DateOnly(2024, 1, 2), zone, now).IsActive);
    }

    [Theory]
    [InlineData("Europe/Rome", 2024, 3, 31, "2024-03-30T23:00:00Z", "2024-03-31T22:00:00Z", 23)]
    [InlineData("Europe/Rome", 2024, 10, 27, "2024-10-26T22:00:00Z", "2024-10-27T23:00:00Z", 25)]
    [InlineData("America/Sao_Paulo", 2018, 11, 4, "2018-11-04T03:00:00Z", "2018-11-05T02:00:00Z", 23)]
    public void LocalDayUsesRealElapsedDuration(string id, int year, int month, int day, string start, string end, int hours)
    {
        var task = Completed(start, end);
        var result = TaskDailyView.Calculate(task, new DateOnly(year, month, day),
            BrowserTimeZone.Find(id), DateTimeOffset.Parse(end));
        Assert.True(result.IsActive);
        Assert.Equal(TimeSpan.FromHours(hours), result.TotalEffort);
        Assert.Equal(TimeSpan.FromHours(hours), result.DailyEffort);
    }

    [Fact]
    public void SkippedLocalDayContainsNoTaskTime()
    {
        var zone = BrowserTimeZone.Find("Pacific/Apia");
        var task = Completed("2011-12-29T10:00:00Z", "2011-12-31T10:00:00Z");
        var now = DateTimeOffset.Parse("2012-01-01T00:00:00Z");
        Assert.False(TaskDailyView.Calculate(task, new DateOnly(2011, 12, 30), zone, now).IsActive);
        var following = TaskDailyView.Calculate(task, new DateOnly(2011, 12, 31), zone, now);
        Assert.True(following.IsActive);
        Assert.Equal(TimeSpan.FromHours(24), following.DailyEffort);
    }
}
