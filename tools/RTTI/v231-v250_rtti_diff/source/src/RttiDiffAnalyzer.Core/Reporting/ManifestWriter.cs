using System.Text.Json;

namespace RttiDiffAnalyzer.Reporting;

public sealed class ManifestWriter
{
    public string FileName => "rtti-diff-manifest.json";

    public async Task WriteAsync(
        Stream destination,
        ReportContext context,
        IReadOnlyList<OutputArtifact> artifacts,
        CancellationToken cancellationToken)
    {
        using var writer = new Utf8JsonWriter(destination, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        writer.WriteString("schemaVersion", ToolInfo.ReportSchemaVersion);
        writer.WriteString("generatedAtUtc", context.Metrics.StartedAtUtc);
        writer.WriteNumber("durationMilliseconds", context.Metrics.DurationMilliseconds);
        JsonReportWriter.WriteTool(writer, context.Tool);
        JsonReportWriter.WriteSources(writer, context.OldSource, context.NewSource);
        writer.WritePropertyName("artifacts");
        writer.WriteStartArray();
        foreach (var artifact in artifacts.OrderBy(item => item.FileName, StringComparer.Ordinal))
        {
            writer.WriteStartObject();
            writer.WriteString("fileName", artifact.FileName);
            writer.WriteNumber("byteLength", artifact.ByteLength);
            writer.WriteString("sha256", artifact.Sha256);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
