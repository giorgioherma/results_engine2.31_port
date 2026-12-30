using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;

namespace RttiDiffAnalyzer.Reports;

public sealed record ReportQuery
{
    public string? Text { get; init; }
    public IReadOnlyCollection<ChangeSeverity>? Severities { get; init; }
    public IReadOnlyCollection<RttiEntityKind>? EntityKinds { get; init; }
    public IReadOnlyCollection<ChangeKind>? ChangeKinds { get; init; }
    public IReadOnlyCollection<ChangeConfidence>? Confidences { get; init; }
    public int PageSize { get; init; } = 25;
    public string? Cursor { get; init; }
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount, string? NextCursor, string? Error = null);

public sealed class CanonicalReport
{
    private readonly string _identity;
    public string SchemaVersion => "1.0";
    public ToolMetadata Tool { get; }
    public InputIdentity OldSource { get; }
    public InputIdentity NewSource { get; }
    public DiffSummary Summary { get; }
    public IReadOnlyList<ClassifiedChange> Changes { get; }

    internal CanonicalReport(ToolMetadata tool, InputIdentity oldSource, InputIdentity newSource, DiffSummary summary, IEnumerable<ClassifiedChange> changes)
    {
        Tool = tool;
        OldSource = oldSource;
        NewSource = newSource;
        Summary = summary;
        Changes = Array.AsReadOnly(changes.OrderBy(item => item.EntityPath, StringComparer.Ordinal).ThenBy(item => item.ChangeKind)
            .ThenBy(item => item.Id, StringComparer.Ordinal).ToArray());
        _identity = Digest(JsonSerializer.Serialize(new { Tool, OldSource, NewSource, Summary, Changes }));
    }

    public PagedResult<ClassifiedChange> Search(ReportQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var size = Math.Clamp(query.PageSize, 1, 100);
        var text = query.Text?.Trim() ?? "";
        var key = Digest(JsonSerializer.Serialize(new { Report = _identity, Text = text.ToUpperInvariant(),
            Severities = Values(query.Severities), EntityKinds = Values(query.EntityKinds), ChangeKinds = Values(query.ChangeKinds),
            Confidences = Values(query.Confidences), PageSize = size }));
        var filtered = Changes.Where(change =>
            Matches(query.Severities, change.Severity) && Matches(query.EntityKinds, change.EntityKind) &&
            Matches(query.ChangeKinds, change.ChangeKind) && Matches(query.Confidences, change.Confidence) &&
            (text.Length == 0 || FactualFields(change).Any(field => field?.Contains(text, StringComparison.OrdinalIgnoreCase) == true))).ToArray();
        var offset = 0;
        if (query.Cursor is not null)
        {
            try
            {
                // A versioned, report/query-bound token prevents accidental reuse after filters or report content change.
                var parts = Encoding.UTF8.GetString(Convert.FromBase64String(query.Cursor)).Split(':');
                if (parts.Length != 4 || parts[0] != "1" || parts[1] != key ||
                    !int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out offset) ||
                    offset <= 0 || offset >= filtered.Length || offset % size != 0 || parts[3] != Digest(string.Join(':', parts.Take(3))) ||
                    query.Cursor != Convert.ToBase64String(Encoding.UTF8.GetBytes(string.Join(':', parts))))
                    return InvalidCursor();
            }
            catch (FormatException) { return InvalidCursor(); }
        }
        var items = Array.AsReadOnly(filtered.Skip(offset).Take(size).ToArray());
        var nextOffset = offset + items.Count;
        string? nextCursor = null;
        if (nextOffset < filtered.Length)
        {
            var payload = $"1:{key}:{nextOffset.ToString(CultureInfo.InvariantCulture)}";
            nextCursor = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{payload}:{Digest(payload)}"));
        }
        return new(items, filtered.Length, nextCursor);
    }

    private static PagedResult<ClassifiedChange> InvalidCursor() => new(Array.Empty<ClassifiedChange>(), 0, null, "Invalid report query cursor.");
    private static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static int[] Values<T>(IReadOnlyCollection<T>? values) where T : struct, Enum =>
        values?.Select(value => Convert.ToInt32(value, CultureInfo.InvariantCulture)).Distinct().Order().ToArray() ?? [];
    private static bool Matches<T>(IReadOnlyCollection<T>? values, T value) => values is null || values.Count == 0 || values.Contains(value);

    private static IEnumerable<string?> FactualFields(ClassifiedChange change)
    {
        yield return change.Id;
        yield return change.EntityPath;
        yield return change.EntityKind.ToString();
        yield return change.ChangeKind.ToString();
        foreach (var delta in change.Deltas)
        {
            yield return delta.Field;
            yield return delta.OldValue;
            yield return delta.NewValue;
        }
        foreach (var candidate in change.RelatedCandidates) yield return candidate;
    }
}
