namespace SpikeTime.AcceptanceTests.Fixtures;

public enum SanitizedOutputSource
{
    ProcessLog,
    Response,
    Telemetry
}

public sealed record SanitizedOutputFinding(
    SanitizedOutputSource Source,
    bool ContainsSensitiveValue);

public sealed class SanitizedOutputCapture
{
    private readonly List<SanitizedOutputFinding> _findings = [];

    public IReadOnlyList<SanitizedOutputFinding> Findings => _findings.AsReadOnly();

    public void Inspect(
        SanitizedOutputSource source,
        string content,
        IEnumerable<string> sensitiveValues)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(sensitiveValues);

        var containsSensitiveValue = sensitiveValues
            .Where(value => !string.IsNullOrEmpty(value))
            .Any(value => content.Contains(value, StringComparison.Ordinal));
        _findings.Add(new SanitizedOutputFinding(source, containsSensitiveValue));
    }

    public void AssertNoSensitiveValues()
    {
        var affectedSources = _findings
            .Where(finding => finding.ContainsSensitiveValue)
            .Select(finding => finding.Source)
            .Distinct()
            .ToArray();

        if (affectedSources.Length > 0)
        {
            throw new InvalidOperationException(
                $"Sensitive values were found in captured output sources: {string.Join(", ", affectedSources)}.");
        }
    }

    public async Task WriteSummaryAsync(TextWriter writer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(writer);

        foreach (var finding in _findings)
        {
            var status = finding.ContainsSensitiveValue
                ? "sensitive value detected"
                : "no sensitive value detected";
            await writer.WriteLineAsync($"{finding.Source}: {status}".AsMemory(), cancellationToken);
        }
    }
}
