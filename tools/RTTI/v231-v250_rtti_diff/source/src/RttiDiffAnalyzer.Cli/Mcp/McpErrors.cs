namespace RttiDiffAnalyzer.Cli.Mcp;

public static class McpErrorCodes
{
    public const string ObjectNotFound = "OBJECT_NOT_FOUND";
    public const string InvalidCursor = "INVALID_CURSOR";
    public const string InvalidRequest = "INVALID_REQUEST";
    public const string SourceInvalid = "SOURCE_INVALID";
    public const string ReportInvalid = "REPORT_INVALID";
    public const string JobAlreadyRunning = "JOB_ALREADY_RUNNING";
    public const string JobNotFound = "JOB_NOT_FOUND";
    public const string WriteUnavailable = "WRITE_UNAVAILABLE";
    public const string OutputExists = "OUTPUT_EXISTS";
    public const string AccessDenied = "ACCESS_DENIED";
}

public sealed record McpError(string Code, string Message);

public sealed record McpResponse<T>(string SchemaVersion, T? Data, McpError? Error)
{
    public static McpResponse<T> Success(T data) => new(ExplorerMcpTools.ContractVersion, data, null);

    public static McpResponse<T> Failure(string code, string message) =>
        new(ExplorerMcpTools.ContractVersion, default, new(code, message));
}
