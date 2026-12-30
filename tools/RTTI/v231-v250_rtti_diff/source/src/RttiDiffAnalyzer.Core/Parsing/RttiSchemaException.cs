namespace RttiDiffAnalyzer.Parsing;

public sealed class RttiSchemaException : IOException
{
    public RttiSchemaException(string logicalPath, string reason, Exception? innerException = null)
        : base($"RTTI schema '{ToolInfo.AdapterSchemaVersion}' rejected '{logicalPath}': {reason}", innerException)
    {
        LogicalPath = logicalPath;
        AdapterSchemaVersion = ToolInfo.AdapterSchemaVersion;
    }

    public string LogicalPath { get; }

    public string AdapterSchemaVersion { get; }
}
