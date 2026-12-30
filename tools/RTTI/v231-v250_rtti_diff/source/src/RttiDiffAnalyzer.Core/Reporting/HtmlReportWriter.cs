using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using RttiDiffAnalyzer.Navigation;

namespace RttiDiffAnalyzer.Reporting;

public sealed class HtmlReportWriter : IReportWriter
{
    private const string CssPlaceholder = "{{CSS}}";
    private const string DataPlaceholder = "{{DATA}}";
    private const string JavaScriptPlaceholder = "{{JS}}";

    public string FileName => "rtti-diff-report.html";

    public async Task WriteAsync(Stream destination, ReportContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(context);

        var assembly = typeof(HtmlReportWriter).Assembly;
        var template = ReadResource(assembly, "report-template.html");
        var css = ReadResource(assembly, "report.css");
        var javaScript = ReadResource(assembly, "report.mjs");
        await using var jsonStream = new MemoryStream();
        await new JsonReportWriter().WriteAsync(jsonStream, context, cancellationToken).ConfigureAwait(false);
        var json = AddDomainAnnotations(Encoding.UTF8.GetString(jsonStream.ToArray()), context);
        var html = ComposeTemplate(template, css, json, javaScript);

        var bytes = Encoding.UTF8.GetBytes(html);
        await destination.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
    }

    private static string AddDomainAnnotations(string json, ReportContext context)
    {
        var root = JsonNode.Parse(json)?.AsObject()
            ?? throw new InvalidDataException("Generated HTML report data is invalid.");
        var changes = root["changes"]?.AsArray()
            ?? throw new InvalidDataException("Generated HTML report data has no changes array.");
        var sourceById = context.Changes.ToDictionary(change => change.Id, StringComparer.Ordinal);
        foreach (var item in changes)
        {
            var change = item?.AsObject() ?? throw new InvalidDataException("Generated HTML change is invalid.");
            var id = change["id"]?.GetValue<string>() ?? throw new InvalidDataException("Generated HTML change has no id.");
            if (!sourceById.TryGetValue(id, out var source)) throw new InvalidDataException("Generated HTML change id is unknown.");
            change["domains"] = new JsonArray(DomainClassifier.Classify(source).Select(annotation =>
                (JsonNode)new JsonObject
                {
                    ["domainId"] = annotation.DomainId,
                    ["confidence"] = annotation.Confidence.ToString(),
                    ["ruleId"] = annotation.RuleId,
                    ["evidence"] = new JsonArray(annotation.Evidence.Select(value => (JsonNode)JsonValue.Create(value)!).ToArray()),
                }).ToArray());
        }
        return root.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Default });
    }

    private static string ComposeTemplate(string template, string css, string json, string javaScript)
    {
        var replacements = new[]
        {
            (Placeholder: CssPlaceholder, Value: css),
            (Placeholder: DataPlaceholder, Value: json),
            (Placeholder: JavaScriptPlaceholder, Value: javaScript),
        };
        var placements = replacements
            .Select(replacement =>
            {
                var index = template.IndexOf(replacement.Placeholder, StringComparison.Ordinal);
                if (index < 0 || template.LastIndexOf(replacement.Placeholder, StringComparison.Ordinal) != index)
                {
                    throw new InvalidOperationException($"HTML report template must contain exactly one {replacement.Placeholder} placeholder.");
                }
                return (replacement.Placeholder, replacement.Value, Index: index);
            })
            .OrderBy(placement => placement.Index)
            .ToArray();

        var capacity = template.Length + replacements.Sum(replacement => replacement.Value.Length - replacement.Placeholder.Length);
        var builder = new StringBuilder(capacity);
        var cursor = 0;
        foreach (var placement in placements)
        {
            builder.Append(template, cursor, placement.Index - cursor);
            builder.Append(placement.Value);
            cursor = placement.Index + placement.Placeholder.Length;
        }
        builder.Append(template, cursor, template.Length - cursor);
        return builder.ToString();
    }

    private static string ReadResource(Assembly assembly, string suffix)
    {
        var resourceName = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith(suffix, StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded report resource not found: {suffix}");
        using var reader = new StreamReader(stream, Encoding.UTF8, true);
        return reader.ReadToEnd();
    }
}
