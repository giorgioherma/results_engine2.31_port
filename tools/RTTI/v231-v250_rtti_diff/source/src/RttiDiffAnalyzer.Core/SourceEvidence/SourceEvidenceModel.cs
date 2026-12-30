using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.SourceEvidence;

public enum SourceEvidenceSide
{
    Old,
    New,
}

public enum SourceLocationState
{
    Exact,
    DocumentOnly,
    Ambiguous,
    MissingSide,
    SourceUnavailable,
    SourceChanged,
    InvalidDocument,
}

public sealed record SourceRange(
    string JsonPointer,
    int StartLine,
    int StartColumn,
    int EndLine,
    int EndColumn);

public sealed record SourceLocation(
    SourceLocationState State,
    string? LogicalPath,
    SourceRange? Range,
    string? Diagnostic);

public sealed record SourceEvidenceRequest(
    InputIdentity ExpectedSource,
    ClassifiedChange Change,
    SourceEvidenceSide Side,
    IReadOnlyList<string> CandidatePaths,
    string? ExplicitPath);

public sealed record SourceEvidenceResult(
    SourceLocationState State,
    SourceEvidenceSide Side,
    string? LogicalPath,
    SourceRange? Range,
    byte[]? Utf8Json,
    string ExpectedContentHash,
    string? ActualContentHash,
    string? Diagnostic);

public sealed class VerifiedSourceFragment
{
    internal VerifiedSourceFragment(
        SourceLocationState state,
        SourceEvidenceSide side,
        string? logicalPath,
        SourceRange? range,
        string? content,
        int originalByteCount,
        int emittedByteCount,
        bool truncated,
        IReadOnlyList<string> limitations)
    {
        State = state;
        Side = side;
        LogicalPath = logicalPath;
        Range = range;
        Content = content;
        OriginalByteCount = originalByteCount;
        EmittedByteCount = emittedByteCount;
        Truncated = truncated;
        Limitations = Array.AsReadOnly(limitations.ToArray());
    }

    public SourceLocationState State { get; }

    public SourceEvidenceSide Side { get; }

    public string? LogicalPath { get; }

    public SourceRange? Range { get; }

    public string? Content { get; }

    public int OriginalByteCount { get; }

    public int EmittedByteCount { get; }

    public bool Truncated { get; }

    public IReadOnlyList<string> Limitations { get; }
}
