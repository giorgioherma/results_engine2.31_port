namespace RttiDiffAnalyzer.Model;

public enum DumpSourceKind
{
    Directory,
    Zip,
}

public sealed record InputIdentity(
    string DisplayName,
    string? DeclaredLabel,
    bool LabelVerified,
    DumpSourceKind SourceKind,
    string? ContainerHash,
    string ContentHash,
    string AdapterSchemaVersion);
