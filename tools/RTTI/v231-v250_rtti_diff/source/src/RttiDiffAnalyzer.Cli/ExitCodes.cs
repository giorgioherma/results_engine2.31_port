namespace RttiDiffAnalyzer.Cli;

public static class ExitCodes
{
    public const int Success = 0;
    public const int UsageError = 2;
    public const int InputError = 3;
    public const int OutputError = 4;
    public const int InternalError = 5;
    public const int BreakingChangesDetected = 10;
    public const int Cancelled = 130;
}
