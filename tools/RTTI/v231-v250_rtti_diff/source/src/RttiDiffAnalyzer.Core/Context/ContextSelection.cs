using RttiDiffAnalyzer.SourceEvidence;

namespace RttiDiffAnalyzer.Context;

public sealed record ContextSourceFragments(VerifiedSourceFragment? Old, VerifiedSourceFragment? New);

public sealed record ContextSelection(
    IReadOnlyList<string> ChangeIds,
    IReadOnlyDictionary<string, ContextSourceFragments>? SourceFragments = null);
