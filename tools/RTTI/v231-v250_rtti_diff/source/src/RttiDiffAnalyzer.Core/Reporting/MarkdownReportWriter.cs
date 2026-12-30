using System.Text;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Reporting;

public sealed class MarkdownReportWriter : IReportWriter
{
    private const int DetailLimitPerSeverity = 200;

    public string FileName => "rtti-diff-report.md";

    public async Task WriteAsync(Stream destination, ReportContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(context);
        await using var writer = new StreamWriter(destination, new UTF8Encoding(false), 64 * 1024, leaveOpen: true);

        await writer.WriteLineAsync("# RTTI Diff Report").ConfigureAwait(false);
        await writer.WriteLineAsync().ConfigureAwait(false);
        await writer.WriteLineAsync("> Compatibility levels describe only the observable RTTI source/API fields. This report does not prove ABI, layout, behavioral, or runtime compatibility.").ConfigureAwait(false);
        await writer.WriteLineAsync().ConfigureAwait(false);
        await writer.WriteLineAsync("## Sources").ConfigureAwait(false);
        await writer.WriteLineAsync().ConfigureAwait(false);
        await WriteSourceAsync(writer, "Old", context.OldSource).ConfigureAwait(false);
        await WriteSourceAsync(writer, "New", context.NewSource).ConfigureAwait(false);
        await writer.WriteLineAsync().ConfigureAwait(false);

        await writer.WriteLineAsync("## Summary").ConfigureAwait(false);
        await writer.WriteLineAsync().ConfigureAwait(false);
        await writer.WriteLineAsync($"Total changes: **{context.Summary.Total}**").ConfigureAwait(false);
        await writer.WriteLineAsync().ConfigureAwait(false);
        await WriteCountTableAsync(writer, "Severity", Enum.GetValues<ChangeSeverity>(), context.Summary.BySeverity).ConfigureAwait(false);
        await WriteCountTableAsync(writer, "Entity kind", Enum.GetValues<RttiEntityKind>(), context.Summary.ByEntityKind).ConfigureAwait(false);
        await WriteCountTableAsync(writer, "Change kind", Enum.GetValues<ChangeKind>(), context.Summary.ByChangeKind).ConfigureAwait(false);

        await writer.WriteLineAsync("## Changes").ConfigureAwait(false);
        await writer.WriteLineAsync().ConfigureAwait(false);
        foreach (var severity in Enum.GetValues<ChangeSeverity>())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var group = context.Changes
                .Where(change => change.Severity == severity)
                .OrderBy(change => change.EntityPath, StringComparer.Ordinal)
                .ThenBy(change => change.ChangeKind)
                .ToArray();
            if (group.Length == 0)
            {
                continue;
            }

            await writer.WriteLineAsync($"### {severity} ({group.Length})").ConfigureAwait(false);
            await writer.WriteLineAsync().ConfigureAwait(false);
            foreach (var change in group.Take(DetailLimitPerSeverity))
            {
                await WriteChangeAsync(writer, change).ConfigureAwait(false);
            }

            var omitted = group.Length - DetailLimitPerSeverity;
            if (omitted > 0)
            {
                await writer.WriteLineAsync($"{omitted} additional {severity} changes omitted from this Markdown section.").ConfigureAwait(false);
                await writer.WriteLineAsync().ConfigureAwait(false);
            }
        }

        var links = new List<string>();
        if (context.SelectedFormats.Contains(ReportFormat.Json))
        {
            links.Add("[JSON report](rtti-diff-report.json)");
        }

        if (context.SelectedFormats.Contains(ReportFormat.Html))
        {
            links.Add("[HTML report](rtti-diff-report.html)");
        }

        await writer.WriteLineAsync("## Complete data").ConfigureAwait(false);
        await writer.WriteLineAsync().ConfigureAwait(false);
        if (links.Count > 0)
        {
            await writer.WriteLineAsync($"See {string.Join(" and ", links)}.").ConfigureAwait(false);
        }
        else
        {
            await writer.WriteLineAsync("Re-run with `--format all` to generate complete JSON and interactive HTML reports.").ConfigureAwait(false);
        }

        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task WriteSourceAsync(StreamWriter writer, string role, InputIdentity source)
    {
        var label = source.DeclaredLabel ?? "unlabelled";
        await writer.WriteLineAsync($"- **{role}:** {Escape(label)} ({Escape(source.DisplayName)})").ConfigureAwait(false);
        await writer.WriteLineAsync($"  - Label verified: `{source.LabelVerified.ToString().ToLowerInvariant()}`").ConfigureAwait(false);
        await writer.WriteLineAsync($"  - Content SHA-256: `{source.ContentHash}`").ConfigureAwait(false);
        if (source.ContainerHash is not null)
        {
            await writer.WriteLineAsync($"  - Container SHA-256: `{source.ContainerHash}`").ConfigureAwait(false);
        }
    }

    private static async Task WriteCountTableAsync<T>(
        StreamWriter writer,
        string heading,
        IEnumerable<T> keys,
        IReadOnlyDictionary<T, int> counts)
        where T : struct, Enum
    {
        await writer.WriteLineAsync($"### {heading}").ConfigureAwait(false);
        await writer.WriteLineAsync().ConfigureAwait(false);
        await writer.WriteLineAsync($"| {heading} | Count |").ConfigureAwait(false);
        await writer.WriteLineAsync("|---|---:|").ConfigureAwait(false);
        foreach (var key in keys)
        {
            await writer.WriteLineAsync($"| {key} | {counts.GetValueOrDefault(key)} |").ConfigureAwait(false);
        }

        await writer.WriteLineAsync().ConfigureAwait(false);
    }

    private static async Task WriteChangeAsync(StreamWriter writer, ClassifiedChange change)
    {
        await writer.WriteLineAsync($"#### {Escape(change.EntityPath)}").ConfigureAwait(false);
        await writer.WriteLineAsync().ConfigureAwait(false);
        await writer.WriteLineAsync($"- Entity: {change.EntityKind}").ConfigureAwait(false);
        await writer.WriteLineAsync($"- Change: {change.ChangeKind}").ConfigureAwait(false);
        await writer.WriteLineAsync($"- Confidence: {change.Confidence}").ConfigureAwait(false);
        await writer.WriteLineAsync($"- Rule: {Escape(change.RuleCode)}").ConfigureAwait(false);
        await writer.WriteLineAsync($"- Reason: {Escape(change.Rationale)}").ConfigureAwait(false);
        if (change.Deltas.Count > 0)
        {
            await writer.WriteLineAsync().ConfigureAwait(false);
            await writer.WriteLineAsync("| Field | Before | After |").ConfigureAwait(false);
            await writer.WriteLineAsync("|---|---|---|").ConfigureAwait(false);
            foreach (var delta in change.Deltas.OrderBy(item => item.Field, StringComparer.Ordinal))
            {
                await writer.WriteLineAsync($"| {Escape(delta.Field)} | {Escape(delta.OldValue ?? "null")} | {Escape(delta.NewValue ?? "null")} |").ConfigureAwait(false);
            }
        }

        await writer.WriteLineAsync().ConfigureAwait(false);
    }

    private static string Escape(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var character in value.Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal))
        {
            if (character is '\\' or '`' or '*' or '_' or '[' or ']' or '#' or '|')
            {
                builder.Append('\\');
            }

            builder.Append(character);
        }

        return builder.ToString();
    }
}
