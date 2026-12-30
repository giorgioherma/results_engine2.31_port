using RttiDiffAnalyzer.Reporting;

namespace RttiDiffAnalyzer.Cli;

public sealed class CliInputException : Exception
{
    public CliInputException(string message) : base(message) { }

    public CliInputException(string message, Exception innerException) : base(message, innerException) { }
}

public sealed class CliOutputException : Exception
{
    public CliOutputException(string message) : base(message) { }

    public CliOutputException(string message, Exception innerException) : base(message, innerException) { }
}

public sealed record CliRunResult(DiffSummary Summary, string OutputDirectory, string? HtmlReportPath);

public interface ICliComparisonRunner
{
    Task<CliRunResult> RunAsync(CliOptions options, CancellationToken cancellationToken);
}

public enum CliPipelineStage { LoadingOld, LoadingNew, Comparing, Publishing, Completed }

public interface IProgressReportingCliComparisonRunner
{
    Task<CliRunResult> RunAsync(
        CliOptions options,
        IProgress<CliPipelineStage>? progress,
        CancellationToken cancellationToken);
}

public interface IHtmlReportLauncher
{
    void Open(string path);
}
