using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Workflow;

namespace RttiDiffAnalyzer.Cli;

internal static class CliOutputSafety
{
    public static void Validate(CliOptions options) =>
        ComparisonOutputSafety.Validate(new(
            options.OldPath!,
            options.NewPath!,
            options.OldLabel,
            options.NewLabel,
            options.OutputDirectory!,
            SelectedFormats(options.Format),
            options.Overwrite));

    private static IReadOnlySet<ReportFormat> SelectedFormats(CliReportFormat format) => format switch
    {
        CliReportFormat.Json => new HashSet<ReportFormat> { ReportFormat.Json },
        CliReportFormat.Markdown => new HashSet<ReportFormat> { ReportFormat.Markdown },
        CliReportFormat.Html => new HashSet<ReportFormat> { ReportFormat.Html },
        _ => new HashSet<ReportFormat> { ReportFormat.Json, ReportFormat.Markdown, ReportFormat.Html },
    };
}
