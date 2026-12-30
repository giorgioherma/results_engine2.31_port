using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Reporting;

public enum ReportFormat
{
    Json,
    Markdown,
    Html,
}

public sealed record ToolMetadata(string Name, string Version, string RuleSetVersion);

public sealed record RunMetrics(DateTimeOffset StartedAtUtc, long DurationMilliseconds);

public sealed record DiffSummary(
    int Total,
    IReadOnlyDictionary<ChangeSeverity, int> BySeverity,
    IReadOnlyDictionary<RttiEntityKind, int> ByEntityKind,
    IReadOnlyDictionary<ChangeKind, int> ByChangeKind)
{
    public static DiffSummary Create(IReadOnlyList<ClassifiedChange> changes) => new(
        changes.Count,
        Count(changes, item => item.Severity),
        Count(changes, item => item.EntityKind),
        Count(changes, item => item.ChangeKind));

    private static IReadOnlyDictionary<T, int> Count<T>(
        IEnumerable<ClassifiedChange> changes,
        Func<ClassifiedChange, T> selector)
        where T : notnull =>
        changes.GroupBy(selector).ToDictionary(group => group.Key, group => group.Count());
}

public sealed record ReportContext(
    InputIdentity OldSource,
    InputIdentity NewSource,
    DiffSummary Summary,
    IReadOnlyList<ClassifiedChange> Changes,
    ToolMetadata Tool,
    RunMetrics Metrics,
    IReadOnlySet<ReportFormat> SelectedFormats);

public sealed record OutputArtifact(string FileName, long ByteLength, string Sha256);

public interface IReportWriter
{
    string FileName { get; }

    Task WriteAsync(Stream destination, ReportContext context, CancellationToken cancellationToken);
}
