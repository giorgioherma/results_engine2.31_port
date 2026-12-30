namespace RttiDiffAnalyzer.Cli;

public sealed record CliOptions(
    string? OldPath,
    string? NewPath,
    string? OldLabel,
    string? NewLabel,
    string? OutputDirectory,
    CliReportFormat Format,
    bool OpenHtml,
    bool FailOnBreaking,
    bool Overwrite,
    bool ShowHelp,
    bool ShowVersion,
    bool ShowGuided)
{
    public static CliOptions Informational(bool help, bool version, bool guided = false) =>
        new(null, null, null, null, null, CliReportFormat.All, false, false, false, help, version, guided);
}

public sealed record ContextCliOptions(string ReportDirectory, string ChangeId, string OutputFile);

public sealed record CliParseResult(CliOptions? Options, ContextCliOptions? ContextOptions, string? Error)
{
    public bool IsSuccess => (Options is not null || ContextOptions is not null) && Error is null;

    public static CliParseResult Success(CliOptions options) => new(options, null, null);

    public static CliParseResult Success(ContextCliOptions options) => new(null, options, null);

    public static CliParseResult Failure(string error) => new(null, null, error);
}
