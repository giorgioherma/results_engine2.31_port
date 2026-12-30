using System.Text.Json;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Reporting;

public sealed class JsonReportWriter : IReportWriter
{
    public string FileName => "rtti-diff-report.json";

    public async Task WriteAsync(Stream destination, ReportContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(context);
        using var writer = new Utf8JsonWriter(destination, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        writer.WriteString("schemaVersion", ToolInfo.ReportSchemaVersion);
        WriteTool(writer, context.Tool);
        WriteSources(writer, context.OldSource, context.NewSource);
        WriteSummary(writer, context.Summary);
        writer.WritePropertyName("changes");
        writer.WriteStartArray();
        foreach (var change in context.Changes.OrderBy(item => item.EntityPath, StringComparer.Ordinal).ThenBy(item => item.ChangeKind))
        {
            WriteChange(writer, change);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    internal static void WriteTool(Utf8JsonWriter writer, ToolMetadata tool)
    {
        writer.WritePropertyName("tool");
        writer.WriteStartObject();
        writer.WriteString("name", tool.Name);
        writer.WriteString("version", tool.Version);
        writer.WriteString("ruleSetVersion", tool.RuleSetVersion);
        writer.WriteEndObject();
    }

    internal static void WriteSources(Utf8JsonWriter writer, InputIdentity oldSource, InputIdentity newSource)
    {
        writer.WritePropertyName("sources");
        writer.WriteStartObject();
        writer.WritePropertyName("old");
        WriteSource(writer, oldSource);
        writer.WritePropertyName("new");
        WriteSource(writer, newSource);
        writer.WriteEndObject();
    }

    private static void WriteSource(Utf8JsonWriter writer, InputIdentity source)
    {
        writer.WriteStartObject();
        writer.WriteString("displayName", source.DisplayName);
        WriteNullableString(writer, "declaredLabel", source.DeclaredLabel);
        writer.WriteBoolean("labelVerified", source.LabelVerified);
        writer.WriteString("sourceKind", source.SourceKind.ToString());
        WriteNullableString(writer, "containerHash", source.ContainerHash);
        writer.WriteString("contentHash", source.ContentHash);
        writer.WriteString("adapterSchemaVersion", source.AdapterSchemaVersion);
        writer.WriteEndObject();
    }

    private static void WriteSummary(Utf8JsonWriter writer, DiffSummary summary)
    {
        writer.WritePropertyName("summary");
        writer.WriteStartObject();
        writer.WriteNumber("total", summary.Total);
        WriteCounts(writer, "bySeverity", Enum.GetValues<ChangeSeverity>(), summary.BySeverity);
        WriteCounts(writer, "byEntityKind", Enum.GetValues<RttiEntityKind>(), summary.ByEntityKind);
        WriteCounts(writer, "byChangeKind", Enum.GetValues<ChangeKind>(), summary.ByChangeKind);
        writer.WriteEndObject();
    }

    private static void WriteCounts<T>(Utf8JsonWriter writer, string property, IEnumerable<T> keys, IReadOnlyDictionary<T, int> counts)
        where T : struct, Enum
    {
        writer.WritePropertyName(property);
        writer.WriteStartObject();
        foreach (var key in keys)
        {
            writer.WriteNumber(key.ToString(), counts.GetValueOrDefault(key));
        }

        writer.WriteEndObject();
    }

    private static void WriteChange(Utf8JsonWriter writer, ClassifiedChange change)
    {
        writer.WriteStartObject();
        writer.WriteString("id", change.Id);
        writer.WriteString("entityPath", change.EntityPath);
        writer.WriteString("entityKind", change.EntityKind.ToString());
        writer.WriteString("changeKind", change.ChangeKind.ToString());
        writer.WriteString("severity", change.Severity.ToString());
        writer.WriteString("confidence", change.Confidence.ToString());
        writer.WriteString("ruleCode", change.RuleCode);
        writer.WriteString("rationale", change.Rationale);
        writer.WritePropertyName("deltas");
        writer.WriteStartArray();
        foreach (var delta in change.Deltas.OrderBy(item => item.Field, StringComparer.Ordinal))
        {
            writer.WriteStartObject();
            writer.WriteString("field", delta.Field);
            WriteNullableString(writer, "oldValue", delta.OldValue);
            WriteNullableString(writer, "newValue", delta.NewValue);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WritePropertyName("relatedCandidates");
        writer.WriteStartArray();
        foreach (var candidate in change.RelatedCandidates.OrderBy(item => item, StringComparer.Ordinal))
        {
            writer.WriteStringValue(candidate);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    internal static void WriteNullableString(Utf8JsonWriter writer, string property, string? value)
    {
        if (value is null)
        {
            writer.WriteNull(property);
        }
        else
        {
            writer.WriteString(property, value);
        }
    }
}
