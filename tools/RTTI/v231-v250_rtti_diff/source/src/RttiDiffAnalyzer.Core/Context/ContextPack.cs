namespace RttiDiffAnalyzer.Context;

public sealed record ContextPack(
    string SchemaVersion,
    string ReportSchemaVersion,
    ContextPackTool Tool,
    ContextPackNavigation Navigation,
    ContextPackLimits Limits,
    ContextPackSources Sources,
    ContextPackSelection Selection,
    IReadOnlyList<ContextPackChange> Changes,
    ContextPackTruncation Truncation);

public sealed record ContextPackTool(string Name, string Version, string RuleSetVersion);
public sealed record ContextPackNavigation(string SchemaVersion, string RulePackVersion);
public sealed record ContextPackLimits(int MaxChanges, int MaxFragmentBytes, int MaxSerializedBytes);
public sealed record ContextPackSources(ContextPackSource Old, ContextPackSource New);
public sealed record ContextPackSource(string? DeclaredLabel, bool LabelVerified, string SourceKind,
    string? ContainerHash, string ContentHash, string AdapterSchemaVersion);
public sealed record ContextPackSelection(IReadOnlyList<string> RequestedChangeIds, int ChangeCount);
public sealed record ContextPackChange(string Id, string EntityPath, string EntityKind, string ChangeKind,
    string Severity, string Confidence, string RuleCode, string Rationale, IReadOnlyList<ContextPackDelta> Deltas,
    IReadOnlyList<string> RelatedCandidates, IReadOnlyList<ContextPackAnnotation> Annotations, ContextPackFragments Fragments);
public sealed record ContextPackDelta(string Field, string? OldValue, string? NewValue);
public sealed record ContextPackAnnotation(string DomainId, string Confidence, string RuleId, IReadOnlyList<string> Evidence);
public sealed record ContextPackFragments(ContextPackFragment Old, ContextPackFragment New);
public sealed record ContextPackFragment(bool Available, string? Content, int OriginalBytes, int EmittedBytes,
    bool Truncated, string? Reason);
public sealed record ContextPackTruncation(bool Occurred, int FragmentCount);
