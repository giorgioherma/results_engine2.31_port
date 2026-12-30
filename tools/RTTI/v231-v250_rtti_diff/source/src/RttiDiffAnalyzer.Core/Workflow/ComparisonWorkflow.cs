using System.Diagnostics;
using RttiDiffAnalyzer.Classification;
using RttiDiffAnalyzer.Comparison;
using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Parsing;
using RttiDiffAnalyzer.Reporting;

namespace RttiDiffAnalyzer.Workflow;

public sealed record ComparisonWorkflowRequest(
    string OldPath,
    string NewPath,
    string? OldLabel,
    string? NewLabel,
    string OutputDirectory,
    IReadOnlySet<ReportFormat> Formats,
    bool Overwrite);

public sealed record ComparisonWorkflowResult(DiffSummary Summary, string OutputDirectory, string? HtmlReportPath);

public enum ComparisonStage { LoadingOld, LoadingNew, Comparing, Publishing, Completed }

public interface IComparisonWorkflow
{
    Task<ComparisonWorkflowResult> RunAsync(ComparisonWorkflowRequest request,
        IProgress<ComparisonStage>? progress, CancellationToken cancellationToken);
}

public sealed class ComparisonInputException : Exception
{
    public ComparisonInputException(string message) : base(message) { }
    public ComparisonInputException(string message, Exception innerException) : base(message, innerException) { }
}

public sealed class ComparisonOutputException : Exception
{
    public ComparisonOutputException(string message) : base(message) { }
    public ComparisonOutputException(string message, Exception innerException) : base(message, innerException) { }
}

public sealed class ComparisonWorkflow : IComparisonWorkflow
{
    public async Task<ComparisonWorkflowResult> RunAsync(
        ComparisonWorkflowRequest request,
        IProgress<ComparisonStage>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var started = DateTimeOffset.UtcNow;
        var stopwatch = Stopwatch.StartNew();
        SnapshotLoadResult oldLoad;
        SnapshotLoadResult newLoad;
        try
        {
            progress?.Report(ComparisonStage.LoadingOld);
            var oldSource = await DumpSourceFactory.OpenAsync(request.OldPath, DumpReadLimits.Default, cancellationToken).ConfigureAwait(false);
            progress?.Report(ComparisonStage.LoadingNew);
            var newSource = await DumpSourceFactory.OpenAsync(request.NewPath, DumpReadLimits.Default, cancellationToken).ConfigureAwait(false);
            oldLoad = await RttiDumperReader.LoadAsync(oldSource, request.OldLabel, cancellationToken).ConfigureAwait(false);
            newLoad = await RttiDumperReader.LoadAsync(newSource, request.NewLabel, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ComparisonInputException(exception.Message, exception);
        }

        cancellationToken.ThrowIfCancellationRequested();
        progress?.Report(ComparisonStage.Comparing);
        try
        {
            ComparisonOutputSafety.Validate(request);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new ComparisonOutputException(exception.Message, exception);
        }

        var changes = CompatibilityClassifier.Classify(SnapshotComparer.Compare(oldLoad.Snapshot, newLoad.Snapshot));
        stopwatch.Stop();
        var selectedFormats = request.Formats;
        var context = new ReportContext(
            oldLoad.Identity,
            newLoad.Identity,
            DiffSummary.Create(changes),
            changes,
            new(ToolInfo.ProductName, ToolVersion(), CompatibilityRules.RuleSetVersion),
            new(started, stopwatch.ElapsedMilliseconds),
            selectedFormats);
        var writers = ReportWriters(selectedFormats);
        var outputDirectory = Path.GetFullPath(request.OutputDirectory);
        try
        {
            progress?.Report(ComparisonStage.Publishing);
            await ReportSetPublisher.PublishAsync(
                outputDirectory, request.Overwrite, writers, new ManifestWriter(), context, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new ComparisonOutputException(exception.Message, exception);
        }

        var htmlPath = selectedFormats.Contains(ReportFormat.Html)
            ? Path.Combine(outputDirectory, new HtmlReportWriter().FileName)
            : null;
        progress?.Report(ComparisonStage.Completed);
        return new(context.Summary, outputDirectory, htmlPath);
    }

    private static IReadOnlyList<IReportWriter> ReportWriters(IReadOnlySet<ReportFormat> formats)
    {
        var writers = new List<IReportWriter>(4) { new NavigationReportWriter() };
        if (formats.Contains(ReportFormat.Json)) writers.Add(new JsonReportWriter());
        if (formats.Contains(ReportFormat.Markdown)) writers.Add(new MarkdownReportWriter());
        if (formats.Contains(ReportFormat.Html)) writers.Add(new HtmlReportWriter());
        return writers;
    }

    private static string ToolVersion() =>
        typeof(ComparisonWorkflow).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
}
