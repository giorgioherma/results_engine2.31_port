using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Workflow;

namespace RttiDiffAnalyzer.Cli.Gui;

public enum GuiProgressStage { LoadingOld, LoadingNew, Comparing, Publishing, Completed }

public sealed record GuiProgress(GuiProgressStage Stage, string Message);

public sealed record GuiComparisonRequest(
    SourceCardState OldSource,
    SourceCardState NewSource,
    string OutputPath,
    CliReportFormat Format,
    bool OpenHtmlAfterRun);

public sealed record GuiComparisonResult(
    bool Success,
    bool Cancelled,
    DiffSummary? Summary,
    string? OutputDirectory,
    string? HtmlReportPath,
    string? Diagnostic,
    string? Warning);

public sealed class GuiComparisonController
{
    private readonly IComparisonWorkflow _workflow;
    private readonly IHtmlReportLauncher _launcher;
    private int _active;

    public GuiComparisonController(ICliComparisonRunner runner, IHtmlReportLauncher launcher)
        : this(new CliRunnerWorkflow(runner), launcher) { }

    public GuiComparisonController(IComparisonWorkflow workflow, IHtmlReportLauncher launcher)
    {
        _workflow = workflow ?? throw new ArgumentNullException(nameof(workflow));
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
    }

    public async Task<GuiComparisonResult> RunAsync(
        GuiComparisonRequest request,
        IProgress<GuiProgress>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (Interlocked.CompareExchange(ref _active, 1, 0) != 0)
            throw new InvalidOperationException("A comparison is already running.");
        try
        {
            var validation = Validate(request);
            if (validation is not null) return Failure(validation);
            var output = AvailableOutputPath(request.OutputPath);
            var workflowRequest = new ComparisonWorkflowRequest(
                request.OldSource.Path!, request.NewSource.Path!,
                request.OldSource.DeclaredLabel, request.NewSource.DeclaredLabel,
                output, SelectedFormats(request.Format), false);
            var pipelineProgress = progress is null ? null : new PipelineProgress(progress);
            var run = await _workflow.RunAsync(workflowRequest, pipelineProgress, cancellationToken).ConfigureAwait(false);
            string? warning = null;
            if (request.OpenHtmlAfterRun && run.HtmlReportPath is not null)
            {
                try { _launcher.Open(run.HtmlReportPath); }
                catch (Exception exception) { warning = $"Unable to open HTML report: {exception.Message}"; }
            }
            return new(true, false, run.Summary, run.OutputDirectory, run.HtmlReportPath, null, warning);
        }
        catch (OperationCanceledException)
        {
            return new(false, true, null, null, null, "Comparison cancelled.", null);
        }
        catch (Exception exception)
        {
            return Failure(exception.Message);
        }
        finally
        {
            Interlocked.Exchange(ref _active, 0);
        }
    }

    private static string? Validate(GuiComparisonRequest request)
    {
        if (request.OldSource.Status != SourceValidationStatus.Valid || request.NewSource.Status != SourceValidationStatus.Valid)
            return "Both sources must be valid before comparison.";
        if (SourceSelectionController.RepresentsSameSource(request.OldSource, request.NewSource))
            return "Old and new sources must be distinct.";
        if (string.IsNullOrWhiteSpace(request.OutputPath)) return "A report output path is required.";
        return null;
    }

    private static string AvailableOutputPath(string requested)
    {
        var fullPath = Path.GetFullPath(requested);
        for (var suffix = 1; ; suffix++)
        {
            var candidate = suffix == 1 ? fullPath : $"{fullPath}-{suffix}";
            if (!File.Exists(candidate) && !Directory.Exists(candidate)) return candidate;
        }
    }

    private static GuiComparisonResult Failure(string diagnostic) =>
        new(false, false, null, null, null, diagnostic, null);

    private static IReadOnlySet<ReportFormat> SelectedFormats(CliReportFormat format) => format switch
    {
        CliReportFormat.Json => new HashSet<ReportFormat> { ReportFormat.Json },
        CliReportFormat.Markdown => new HashSet<ReportFormat> { ReportFormat.Markdown },
        CliReportFormat.Html => new HashSet<ReportFormat> { ReportFormat.Html },
        _ => new HashSet<ReportFormat> { ReportFormat.Json, ReportFormat.Markdown, ReportFormat.Html },
    };

    // Retains the existing injectable CLI boundary for callers migrating to the Core workflow.
    private sealed class CliRunnerWorkflow : IComparisonWorkflow
    {
        private readonly ICliComparisonRunner _runner;
        public CliRunnerWorkflow(ICliComparisonRunner runner) =>
            _runner = runner ?? throw new ArgumentNullException(nameof(runner));

        public async Task<ComparisonWorkflowResult> RunAsync(ComparisonWorkflowRequest request,
            IProgress<ComparisonStage>? progress, CancellationToken cancellationToken)
        {
            var format = request.Formats.SetEquals(new[] { ReportFormat.Json }) ? CliReportFormat.Json
                : request.Formats.SetEquals(new[] { ReportFormat.Markdown }) ? CliReportFormat.Markdown
                : request.Formats.SetEquals(new[] { ReportFormat.Html }) ? CliReportFormat.Html
                : CliReportFormat.All;
            var options = new CliOptions(request.OldPath, request.NewPath, request.OldLabel, request.NewLabel,
                request.OutputDirectory, format, false, false, request.Overwrite, false, false, false);
            var result = _runner is IProgressReportingCliComparisonRunner reporting
                ? await reporting.RunAsync(options, progress is null ? null : new CompatibilityProgress(progress), cancellationToken).ConfigureAwait(false)
                : await _runner.RunAsync(options, cancellationToken).ConfigureAwait(false);
            return new(result.Summary, result.OutputDirectory, result.HtmlReportPath);
        }

        private sealed class CompatibilityProgress(IProgress<ComparisonStage> target) : IProgress<CliPipelineStage>
        {
            public void Report(CliPipelineStage value) => target.Report((ComparisonStage)value);
        }
    }

    private sealed class PipelineProgress(IProgress<GuiProgress> target) : IProgress<ComparisonStage>
    {
        public void Report(ComparisonStage value)
        {
            var stage = (GuiProgressStage)value;
            target.Report(new(stage, stage switch
            {
                GuiProgressStage.LoadingOld => "Loading old RTTI snapshot...",
                GuiProgressStage.LoadingNew => "Loading new RTTI snapshot...",
                GuiProgressStage.Comparing => "Comparing normalized RTTI...",
                GuiProgressStage.Publishing => "Publishing reports...",
                _ => "Comparison complete",
            }));
        }
    }
}
