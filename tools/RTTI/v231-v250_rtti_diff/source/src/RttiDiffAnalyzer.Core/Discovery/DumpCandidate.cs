using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Discovery;

public enum DumpCandidateState
{
    Checking,
    Valid,
    Duplicate,
    Invalid,
}

public sealed record DumpCandidate(
    string Path,
    string DisplayName,
    DumpSourceKind SourceKind,
    int DiscoveryDepth,
    DumpCandidateState State,
    string? Diagnostic,
    string? ContentFingerprint = null);

public sealed record DumpStructureProbeResult(DumpCandidateState State, string? Diagnostic)
{
    public static DumpStructureProbeResult Valid { get; } = new(DumpCandidateState.Valid, null);

    public static DumpStructureProbeResult Invalid(string diagnostic) => new(DumpCandidateState.Invalid, diagnostic);
}
