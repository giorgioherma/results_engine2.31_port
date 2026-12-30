using System.Text.Json;
using RttiDiffAnalyzer.Navigation;

namespace RttiDiffAnalyzer.Reporting;

/// <summary>Auxiliary annotations keyed by canonical change ID; independent of canonical schema 1.0.</summary>
public sealed class NavigationReportWriter : IReportWriter
{
    public const string SchemaVersion = "1.0";

    public string FileName => "rtti-diff-navigation.json";

    public async Task WriteAsync(Stream destination, ReportContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();
        using var writer = new Utf8JsonWriter(destination, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        writer.WriteString("schemaVersion", SchemaVersion);
        writer.WriteString("rulePackVersion", DomainRulePack.Version);
        writer.WritePropertyName("changes");
        writer.WriteStartArray();
        foreach (var change in context.Changes.OrderBy(item => item.EntityPath, StringComparer.Ordinal)
                     .ThenBy(item => item.ChangeKind).ThenBy(item => item.Id, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            writer.WriteStartObject();
            writer.WriteString("changeId", change.Id);
            writer.WritePropertyName("annotations");
            writer.WriteStartArray();
            foreach (var annotation in DomainClassifier.Classify(change))
            {
                writer.WriteStartObject();
                writer.WriteString("domainId", annotation.DomainId);
                writer.WriteString("confidence", annotation.Confidence.ToString());
                writer.WriteString("ruleId", annotation.RuleId);
                writer.WritePropertyName("evidence");
                writer.WriteStartArray();
                foreach (var evidence in annotation.Evidence) writer.WriteStringValue(evidence);
                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }
}
