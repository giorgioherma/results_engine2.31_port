using System.Text;
using System.Text.Json;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Navigation;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Reports;
using RttiDiffAnalyzer.SourceEvidence;

namespace RttiDiffAnalyzer.Context;

public sealed class ContextPackWriter
{
    public const string SchemaVersion = "1.0";
    public const int MaximumChanges = 100;
    public const int MaximumFragmentBytes = 32 * 1024;
    public const int MaximumSerializedBytes = 1024 * 1024;

    private const string MissingFragmentReason =
        "Source text is not available in canonical report 1.0; only report evidence is included.";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    public async Task WriteAsync(CanonicalReport report, ContextSelection selection, Stream destination,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(destination);
        cancellationToken.ThrowIfCancellationRequested();
        if (!destination.CanWrite) throw new ArgumentException("Destination stream must be writable.", nameof(destination));
        if (selection.ChangeIds is null || selection.ChangeIds.Count is < 1 or > MaximumChanges)
            throw new ArgumentOutOfRangeException(nameof(selection), $"A context pack must select between 1 and {MaximumChanges} changes.");

        var requested = selection.ChangeIds.Select(id => string.IsNullOrWhiteSpace(id)
            ? throw new ArgumentException("Change IDs cannot be blank.", nameof(selection)) : id).ToArray();
        if (requested.Distinct(StringComparer.Ordinal).Count() != requested.Length)
            throw new ArgumentException("Change IDs must be unique.", nameof(selection));

        var requestedSet = requested.ToHashSet(StringComparer.Ordinal);
        var missing = requestedSet.Except(report.Changes.Select(change => change.Id), StringComparer.Ordinal)
            .OrderBy(id => id, StringComparer.Ordinal).FirstOrDefault();
        if (missing is not null) throw new KeyNotFoundException($"Change '{missing}' was not found in the report.");

        var packedChanges = new List<ContextPackChange>(requested.Length);
        var truncatedFragments = 0;
        foreach (var change in report.Changes.Where(change => requestedSet.Contains(change.Id)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            ContextSourceFragments? supplied = null;
            selection.SourceFragments?.TryGetValue(change.Id, out supplied);
            var oldFragment = PackFragment(supplied?.Old);
            var newFragment = PackFragment(supplied?.New);
            if (oldFragment.Truncated) truncatedFragments++;
            if (newFragment.Truncated) truncatedFragments++;
            packedChanges.Add(PackChange(change, oldFragment, newFragment));
        }

        var pack = new ContextPack(SchemaVersion, report.SchemaVersion,
            new(Safe(report.Tool.Name), Safe(report.Tool.Version), Safe(report.Tool.RuleSetVersion)),
            new(NavigationReportWriter.SchemaVersion, DomainRulePack.Version),
            new(MaximumChanges, MaximumFragmentBytes, MaximumSerializedBytes),
            new(PackSource(report.OldSource), PackSource(report.NewSource)),
            new(requested.OrderBy(id => id, StringComparer.Ordinal).ToArray(), packedChanges.Count),
            packedChanges.AsReadOnly(), new(truncatedFragments > 0, truncatedFragments));

        await using var buffer = new MemoryStream();
        await JsonSerializer.SerializeAsync(buffer, pack, JsonOptions, cancellationToken).ConfigureAwait(false);
        if (buffer.Length > MaximumSerializedBytes)
            throw new InvalidDataException($"Context pack exceeds the {MaximumSerializedBytes}-byte serialized limit.");
        buffer.Position = 0;
        await buffer.CopyToAsync(destination, cancellationToken).ConfigureAwait(false);
    }

    private static ContextPackSource PackSource(InputIdentity source) => new(SafeNullable(source.DeclaredLabel),
        source.LabelVerified, source.SourceKind.ToString(), SafeNullable(source.ContainerHash), Safe(source.ContentHash),
        Safe(source.AdapterSchemaVersion));

    private static ContextPackChange PackChange(ClassifiedChange change, ContextPackFragment oldFragment,
        ContextPackFragment newFragment) => new(Safe(change.Id), Safe(change.EntityPath), change.EntityKind.ToString(),
        change.ChangeKind.ToString(), change.Severity.ToString(), change.Confidence.ToString(), Safe(change.RuleCode),
        Safe(change.Rationale), change.Deltas.Select(delta => new ContextPackDelta(Safe(delta.Field),
            SafeNullable(delta.OldValue), SafeNullable(delta.NewValue))).ToArray(),
        change.RelatedCandidates.Select(Safe).ToArray(), DomainClassifier.Classify(change).Select(annotation =>
            new ContextPackAnnotation(Safe(annotation.DomainId), annotation.Confidence.ToString(), Safe(annotation.RuleId),
                annotation.Evidence.Select(Safe).ToArray())).ToArray(), new(oldFragment, newFragment));

    private static ContextPackFragment PackFragment(VerifiedSourceFragment? fragment)
    {
        if (fragment is null) return new(false, null, 0, 0, false, MissingFragmentReason);
        if (fragment.State != SourceLocationState.Exact || fragment.Content is null)
        {
            var limitations = fragment.Limitations.Count == 0
                ? "No exact verified source fragment is available."
                : string.Join(" ", fragment.Limitations);
            return new(false, null, fragment.OriginalByteCount, 0, fragment.Truncated,
                Safe($"{fragment.State}: {limitations}"));
        }

        var safe = Safe(fragment.Content);
        var originalBytes = Math.Max(fragment.OriginalByteCount, Encoding.UTF8.GetByteCount(safe));
        var bounded = BoundUtf8(safe, MaximumFragmentBytes);
        var emittedBytes = Encoding.UTF8.GetByteCount(bounded);
        return new(true, bounded, originalBytes, emittedBytes,
            fragment.Truncated || emittedBytes < originalBytes, null);
    }

    private static string BoundUtf8(string value, int maximumBytes)
    {
        if (Encoding.UTF8.GetByteCount(value) <= maximumBytes) return value;
        var low = 0;
        var high = value.Length;
        while (low < high)
        {
            var middle = low + (high - low + 1) / 2;
            var length = middle;
            if (length > 0 && char.IsHighSurrogate(value[length - 1])) length--;
            if (Encoding.UTF8.GetByteCount(value.AsSpan(0, length)) <= maximumBytes) low = middle;
            else high = middle - 1;
        }
        var resultLength = low;
        if (resultLength > 0 && char.IsHighSurrogate(value[resultLength - 1])) resultLength--;
        return value[..resultLength];
    }

    private static string? SafeNullable(string? value) => value is null ? null : Safe(value);

    private static string Safe(string value)
    {
        if (ContainsAbsolutePath(value)) return "[redacted-absolute-path]";
        return value;
    }

    private static bool ContainsAbsolutePath(string value)
    {
        if (value.Contains(@"\\", StringComparison.Ordinal) ||
            value.Contains("file://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("/", StringComparison.Ordinal) || value.Contains(" /", StringComparison.Ordinal)) return true;
        for (var index = 0; index + 2 < value.Length; index++)
        {
            if (char.IsAsciiLetter(value[index]) && value[index + 1] == ':' &&
                value[index + 2] is '\\' or '/') return true;
        }
        return false;
    }
}
