using System.Text.Json;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;

namespace RttiDiffAnalyzer.Reports;

public sealed class CanonicalReportReader
{
    public async Task<CanonicalReport> ReadAsync(string reportDirectory, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reportDirectory);
        cancellationToken.ThrowIfCancellationRequested();
        var descriptor = await ReportCatalog.InspectAsync(reportDirectory, cancellationToken).ConfigureAwait(false);
        if (descriptor.State != ReportIntegrityState.Valid)
            throw new InvalidDataException(string.Join(" ", descriptor.Diagnostics));
        var artifact = descriptor.Artifacts.SingleOrDefault(item => item.FileName == ReportCatalog.CanonicalFileName)
            ?? throw new InvalidDataException("Manifest does not list the canonical JSON report.");
        try
        {
            var path = ReportCatalog.ResolveArtifactPath(descriptor.DirectoryPath, artifact.FileName);
            await using var stream = ReportCatalog.OpenRead(path);
            // Verify the exact bytes deserialized, even if an artifact changed since catalog inspection.
            await using var content = new MemoryStream();
            await stream.CopyToAsync(content, cancellationToken).ConfigureAwait(false);
            content.Position = 0;
            await ReportCatalog.VerifyAsync(content, artifact, cancellationToken).ConfigureAwait(false);
            content.Position = 0;
            using var document = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken).ConfigureAwait(false);
            var root = document.RootElement;
            ReportJson.RequireSchema(root);
            var sources = root.GetProperty("sources");
            var changes = root.GetProperty("changes").EnumerateArray().Select(ReadChange).ToArray();
            var summary = root.GetProperty("summary");
            var declaredSummary = new DiffSummary(summary.GetProperty("total").GetInt32(),
                ReadCounts<ChangeSeverity>(summary, "bySeverity"), ReadCounts<RttiEntityKind>(summary, "byEntityKind"), ReadCounts<ChangeKind>(summary, "byChangeKind"));
            return new(ReportJson.ReadTool(root.GetProperty("tool")), ReportJson.ReadSource(sources.GetProperty("old")),
                ReportJson.ReadSource(sources.GetProperty("new")), declaredSummary, changes);
        }
        catch (InvalidDataException) { throw; }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException or ArgumentException)
        {
            throw new InvalidDataException("Canonical report is invalid or unavailable.", exception);
        }
    }

    private static ClassifiedChange ReadChange(JsonElement change) => new(
        ReportJson.String(change, "id"), ReportJson.String(change, "entityPath"), ReportJson.EnumValue<RttiEntityKind>(change, "entityKind"),
        ReportJson.EnumValue<ChangeKind>(change, "changeKind"), ReportJson.EnumValue<ChangeSeverity>(change, "severity"),
        ReportJson.EnumValue<ChangeConfidence>(change, "confidence"), ReportJson.String(change, "ruleCode"), ReportJson.String(change, "rationale"),
        Array.AsReadOnly(change.GetProperty("deltas").EnumerateArray().Select(delta => new FieldDelta(ReportJson.String(delta, "field"),
            ReportJson.NullableString(delta, "oldValue"), ReportJson.NullableString(delta, "newValue"))).ToArray()),
        Array.AsReadOnly(change.GetProperty("relatedCandidates").EnumerateArray().Select(item => item.GetString()
            ?? throw new InvalidDataException("Related candidate is null.")).ToArray()));

    private static IReadOnlyDictionary<T, int> ReadCounts<T>(JsonElement summary, string field) where T : struct, Enum
    {
        var counts = summary.GetProperty(field);
        return new System.Collections.ObjectModel.ReadOnlyDictionary<T, int>(Enum.GetValues<T>().ToDictionary(value => value,
            value => counts.GetProperty(value.ToString()).GetInt32()));
    }
}
