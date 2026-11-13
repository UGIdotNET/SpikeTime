namespace SpikeTime.AcceptanceTests.Fixtures;

public sealed class SanitizedOutputCaptureTests
{
    [Fact]
    public async Task CapturesOnlySanitizedFindingsAndUsesGenericFailureMessages()
    {
        const string sentinel = "secret-marker-not-for-output";
        var capture = new SanitizedOutputCapture();
        capture.Inspect(SanitizedOutputSource.ProcessLog, $"log: {sentinel}", [sentinel]);
        capture.Inspect(SanitizedOutputSource.Response, """{"status":"unavailable"}""", [sentinel]);
        capture.Inspect(SanitizedOutputSource.Telemetry, $"event: {sentinel}", [sentinel]);

        using var writer = new StringWriter();
        await capture.WriteSummaryAsync(writer);
        var report = writer.ToString();
        var exception = Assert.Throws<InvalidOperationException>(capture.AssertNoSensitiveValues);

        Assert.Equal(3, capture.Findings.Count);
        Assert.All(capture.Findings.Where(finding => finding.Source != SanitizedOutputSource.Response),
            finding => Assert.True(finding.ContainsSensitiveValue));
        Assert.DoesNotContain(sentinel, report, StringComparison.Ordinal);
        Assert.DoesNotContain(sentinel, exception.Message, StringComparison.Ordinal);
    }
}
