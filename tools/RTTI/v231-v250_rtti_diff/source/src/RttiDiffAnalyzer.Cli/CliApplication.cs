using System.Diagnostics;
using System.Text.Json;
using RttiDiffAnalyzer.Context;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Reports;
using RttiDiffAnalyzer.Workflow;

namespace RttiDiffAnalyzer.Cli;

public sealed class ShellHtmlReportLauncher : IHtmlReportLauncher
{
    public void Open(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Process.Start(new ProcessStartInfo(Path.GetFullPath(path)) { UseShellExecute = true });
    }
}
public sealed class DefaultCliComparisonRunner : ICliComparisonRunner, IProgressReportingCliComparisonRunner
{
    private readonly IComparisonWorkflow _workflow;

    public DefaultCliComparisonRunner() : this(new ComparisonWorkflow()) { }

    public DefaultCliComparisonRunner(IComparisonWorkflow workflow) =>
        _workflow = workflow ?? throw new ArgumentNullException(nameof(workflow));

    public Task<CliRunResult> RunAsync(CliOptions options, CancellationToken cancellationToken) =>
        RunAsync(options, null, cancellationToken);

    public async Task<CliRunResult> RunAsync(
        CliOptions options,
        IProgress<CliPipelineStage>? progress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        try
        {
            var result = await _workflow.RunAsync(ToWorkflowRequest(options),
                progress is null ? null : new PipelineProgress(progress), cancellationToken).ConfigureAwait(false);
            return new(result.Summary, result.OutputDirectory, result.HtmlReportPath);
        }
        catch (ComparisonInputException exception)
        {
            throw new CliInputException(exception.Message, exception);
        }
        catch (ComparisonOutputException exception)
        {
            throw new CliOutputException(exception.Message, exception);
        }
    }

    internal static ComparisonWorkflowRequest ToWorkflowRequest(CliOptions options) =>
        new(options.OldPath!, options.NewPath!, options.OldLabel, options.NewLabel,
            options.OutputDirectory!, SelectedFormats(options.Format), options.Overwrite);

    internal static IReadOnlySet<ReportFormat> SelectedFormats(CliReportFormat format) => format switch
    {
        CliReportFormat.Json => new HashSet<ReportFormat> { ReportFormat.Json },
        CliReportFormat.Markdown => new HashSet<ReportFormat> { ReportFormat.Markdown },
        CliReportFormat.Html => new HashSet<ReportFormat> { ReportFormat.Html },
        _ => new HashSet<ReportFormat> { ReportFormat.Json, ReportFormat.Markdown, ReportFormat.Html },
    };

    private sealed class PipelineProgress(IProgress<CliPipelineStage> target) : IProgress<ComparisonStage>
    {
        public void Report(ComparisonStage value) => target.Report((CliPipelineStage)value);
    }
}
public sealed class CliApplication
{
    public const string Usage = ToolInfo.ProductName + "\n\n" + """
        Usage:
          RTTIDiffExplorer.Cli.exe compare --old <path> --new <path> --output <directory> [options]
          RTTIDiffExplorer.Cli.exe context --report <directory> --change <stable-id> --output <file>
          RTTIDiffExplorer.Cli.exe mcp --stdio

        Context options:
          --report <directory>     Valid RTTI Diff Explorer report set
          --change <stable-id>     Stable canonical change ID to export
          --output <file>          New JSON context-pack file outside the report set

        Options:
          --old-label <label>       Label for the old snapshot
          --new-label <label>       Label for the new snapshot
          --format <value>          all, json, markdown, or html (default: all)
          --open                    Open the HTML report after success
          --fail-on-breaking        Exit 10 when Breaking changes exist
          --overwrite               Replace an existing report directory
          --guided                  Start the console-guided workflow
          --help                    Show help
          --version                 Show version
        """;

    private readonly ConsoleContext _console;
    private readonly ICliComparisonRunner _runner;
    private readonly IHtmlReportLauncher _launcher;

    public CliApplication(ConsoleContext console, ICliComparisonRunner runner, IHtmlReportLauncher launcher)
    {
        _console = console ?? throw new ArgumentNullException(nameof(console));
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
    }

    public async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        CliOptions? options;
        ContextCliOptions? contextOptions = null;
        if (args.Length == 0)
        {
            if (!_console.IsInteractive)
            {
                _console.Error.WriteLine(Usage);
                return ExitCodes.UsageError;
            }
            options = GuidedMode.Collect(_console, out var guidedCancelled);
            if (options is null) return guidedCancelled ? ExitCodes.Success : ExitCodes.UsageError;
        }
        else
        {
            var parsed = CliOptionsParser.Parse(args);
            if (!parsed.IsSuccess)
            {
                _console.Error.WriteLine(parsed.Error);
                _console.Error.WriteLine(Usage);
                return ExitCodes.UsageError;
            }
            options = parsed.Options!;
            contextOptions = parsed.ContextOptions;
        }

        if (contextOptions is not null)
            return await RunContextAsync(contextOptions, cancellationToken).ConfigureAwait(false);

        if (options.ShowGuided)
        {
            if (!_console.IsInteractive)
            {
                _console.Error.WriteLine("Option '--guided' requires an interactive console.");
                _console.Error.WriteLine(Usage);
                return ExitCodes.UsageError;
            }

            options = GuidedMode.Collect(_console, out var guidedCancelled);
            if (options is null) return guidedCancelled ? ExitCodes.Success : ExitCodes.UsageError;
        }

        if (options.ShowHelp)
        {
            _console.Output.WriteLine(Usage);
            return ExitCodes.Success;
        }
        if (options.ShowVersion)
        {
            _console.Output.WriteLine(typeof(CliApplication).Assembly.GetName().Version?.ToString(3) ?? "0.1.0");
            return ExitCodes.Success;
        }

        try
        {
            _console.Error.WriteLine("Comparing RTTI snapshots...");
            var result = await _runner.RunAsync(options, cancellationToken).ConfigureAwait(false);
            if (options.OpenHtml && result.HtmlReportPath is not null)
            {
                try
                {
                    _launcher.Open(result.HtmlReportPath);
                }
                catch (Exception exception)
                {
                    _console.Error.WriteLine($"Warning: unable to open HTML report: {exception.Message}");
                }
            }
            var breaking = Count(result.Summary, ChangeSeverity.Breaking);
            var exitCode = options.FailOnBreaking && breaking > 0
                ? ExitCodes.BreakingChangesDetected
                : ExitCodes.Success;
            _console.Error.WriteLine("Comparison complete.");
            _console.Output.WriteLine(JsonSerializer.Serialize(new
            {
                total = result.Summary.Total,
                breaking,
                reviewRequired = Count(result.Summary, ChangeSeverity.ReviewRequired),
                compatible = Count(result.Summary, ChangeSeverity.Compatible),
                informational = Count(result.Summary, ChangeSeverity.Informational),
                output = result.OutputDirectory,
                exitCode,
            }));
            return exitCode;
        }
        catch (OperationCanceledException)
        {
            _console.Error.WriteLine("Comparison cancelled.");
            return ExitCodes.Cancelled;
        }
        catch (CliInputException exception)
        {
            _console.Error.WriteLine($"Input error: {exception.Message}");
            return ExitCodes.InputError;
        }
        catch (CliOutputException exception)
        {
            _console.Error.WriteLine($"Output error: {exception.Message}");
            return ExitCodes.OutputError;
        }
        catch (Exception exception)
        {
            _console.Error.WriteLine($"Internal error: {exception.Message}");
            return ExitCodes.InternalError;
        }
    }

    private static int Count(DiffSummary summary, ChangeSeverity severity) =>
        summary.BySeverity.TryGetValue(severity, out var count) ? count : 0;

    private async Task<int> RunContextAsync(ContextCliOptions options, CancellationToken cancellationToken)
    {
        string? temporary = null;
        try
        {
            string reportDirectory;
            try { reportDirectory = Path.GetFullPath(options.ReportDirectory); }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                throw new CliInputException("Report path is invalid.", exception);
            }
            string outputFile;
            try { outputFile = Path.GetFullPath(options.OutputFile); }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            {
                throw new CliOutputException("Context output path is invalid.", exception);
            }
            if (File.Exists(outputFile) || Directory.Exists(outputFile))
                throw new CliOutputException("Context output already exists; choose a new file.");
            if (IsSameOrDescendant(outputFile, reportDirectory))
                throw new CliOutputException("Context output must be outside the report directory.");
            var parent = Path.GetDirectoryName(outputFile);
            if (string.IsNullOrWhiteSpace(parent) || !Directory.Exists(parent))
                throw new CliOutputException("Context output directory does not exist.");

            _console.Error.WriteLine("Building bounded context pack...");
            CanonicalReport report;
            try
            {
                report = await new CanonicalReportReader().ReadAsync(reportDirectory, cancellationToken).ConfigureAwait(false);
            }
            catch (InvalidDataException exception)
            {
                throw new CliInputException(exception.Message, exception);
            }

            temporary = Path.Combine(parent, $".{Path.GetFileName(outputFile)}.{Guid.NewGuid():N}.tmp");
            try
            {
                await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                                 64 * 1024, FileOptions.Asynchronous | FileOptions.WriteThrough))
                {
                    await new ContextPackWriter().WriteAsync(report, new ContextSelection([options.ChangeId]), stream,
                        cancellationToken).ConfigureAwait(false);
                }
                File.Move(temporary, outputFile, false);
                temporary = null;
            }
            catch (KeyNotFoundException exception)
            {
                throw new CliInputException(exception.Message, exception);
            }
            catch (InvalidDataException exception)
            {
                throw new CliInputException(exception.Message, exception);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                throw new CliOutputException(exception.Message, exception);
            }

            _console.Error.WriteLine("Context pack complete.");
            _console.Output.WriteLine(JsonSerializer.Serialize(new
            {
                changeCount = 1,
                output = outputFile,
                schemaVersion = ContextPackWriter.SchemaVersion,
                exitCode = ExitCodes.Success,
            }));
            return ExitCodes.Success;
        }
        catch (OperationCanceledException)
        {
            _console.Error.WriteLine("Context pack cancelled.");
            return ExitCodes.Cancelled;
        }
        catch (CliInputException exception)
        {
            _console.Error.WriteLine($"Input error: {exception.Message}");
            return ExitCodes.InputError;
        }
        catch (CliOutputException exception)
        {
            _console.Error.WriteLine($"Output error: {exception.Message}");
            return ExitCodes.OutputError;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            _console.Error.WriteLine($"Output error: {exception.Message}");
            return ExitCodes.OutputError;
        }
        catch (Exception exception)
        {
            _console.Error.WriteLine($"Internal error: {exception.Message}");
            return ExitCodes.InternalError;
        }
        finally
        {
            if (temporary is not null)
            {
                try { File.Delete(temporary); }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    private static bool IsSameOrDescendant(string candidate, string directory)
    {
        var candidatePath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidate));
        var directoryPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
        return candidatePath.Equals(directoryPath, StringComparison.OrdinalIgnoreCase) ||
               candidatePath.StartsWith(directoryPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
