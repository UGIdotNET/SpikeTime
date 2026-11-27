using SpikeTime.Web.Data;

namespace SpikeTime.Tests;

public class BrowserTimeZoneTests
{
    [Fact]
    public void SameLocalTimeUsesSelectedBrowserZone()
    {
        var local = new DateTime(2024, 1, 15, 12, 0, 0);
        Assert.Equal(DateTimeOffset.Parse("2024-01-15T11:00:00Z"),
            BrowserTimeZone.Find("Europe/Rome").ToInstant(local, null));
        Assert.Equal(DateTimeOffset.Parse("2024-01-15T17:00:00Z"),
            BrowserTimeZone.Find("America/New_York").ToInstant(local, null));
    }

    [Fact]
    public void MissingSpringTimeIsRejected()
    {
        var zone = BrowserTimeZone.Find("Europe/Rome");
        var missing = new DateTime(2024, 3, 31, 2, 30, 0);
        Assert.Throws<InvalidOperationException>(() => zone.GetOffsets(missing));
        Assert.Throws<InvalidOperationException>(() => zone.ToInstant(missing, null));
    }

    [Fact]
    public void AmbiguousTimeRequiresValidOccurrence()
    {
        var zone = BrowserTimeZone.Find("Europe/Rome");
        var local = new DateTime(2024, 10, 27, 2, 30, 0);
        Assert.Equal(new[] { TimeSpan.FromHours(1), TimeSpan.FromHours(2) }, zone.GetOffsets(local).Order());
        Assert.Throws<InvalidOperationException>(() => zone.ToInstant(local, null));
        Assert.Throws<InvalidOperationException>(() => zone.ToInstant(local, TimeSpan.FromHours(3)));
        Assert.Equal(DateTimeOffset.Parse("2024-10-27T00:30:00Z"), zone.ToInstant(local, TimeSpan.FromHours(2)));
        Assert.Equal(DateTimeOffset.Parse("2024-10-27T01:30:00Z"), zone.ToInstant(local, TimeSpan.FromHours(1)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Unknown/Zone")]
    public void MissingOrUnknownZoneIsRejected(string? id) =>
        Assert.Throws<InvalidOperationException>(() => BrowserTimeZone.Find(id));

    [Fact]
    public void InvalidOffsetForUnambiguousTimeIsRejected()
    {
        var zone = BrowserTimeZone.Find("Europe/Rome");
        Assert.Throws<InvalidOperationException>(() =>
            zone.ToInstant(new DateTime(2024, 1, 15, 12, 0, 0), TimeSpan.FromHours(2)));
    }

    [Fact]
    public void ApiaSkippedDateUsesHistoricalIanaRules()
    {
        var local = BrowserTimeZone.Find("Pacific/Apia").ToLocal(DateTimeOffset.Parse("2011-12-30T10:00:00Z"));
        Assert.Equal(new DateTime(2011, 12, 31, 0, 0, 0), local.LocalDateTime.ToDateTimeUnspecified());
        Assert.Equal(TimeSpan.FromHours(14), local.Offset.ToTimeSpan());
    }
}
