namespace RttiDiffAnalyzer.Cli.Mcp;

public sealed record McpToolDefinition(string Name, string Description, bool ReadOnly, string InputSchemaJson);

public sealed record McpServerStatus(string ContractVersion, string ApplicationName, string ApplicationVersion,
    string ReportSchemaVersion, string RuleSetVersion, string Transport);

public sealed record McpAllowedFolder(string Path, string Kind);

public sealed record McpPage<T>(IReadOnlyList<T> Items, int TotalCount, bool Truncated, string? NextCursor);

public sealed record McpDumpItem(string Id, string DisplayName, string SourceKind, string Fingerprint);

public sealed record McpReportItem(string Id, string DisplayName, string Integrity, string Fingerprint);

public sealed record McpSourceIdentity(string DisplayName, string? DeclaredLabel, bool LabelVerified,
    string SourceKind, string? ContainerHash, string ContentHash, string AdapterSchemaVersion);

public sealed record McpEntityCounts(int Classes, int Enums, int Bitfields, int GlobalFunctions);

public sealed record McpDumpValidation(bool Valid, McpSourceIdentity? Identity, McpEntityCounts? Counts);

public sealed record McpCount(string Name, int Count);

public sealed record McpDomainCount(string DomainId, int Count);

public sealed record McpReportSummary(int Total, McpSourceIdentity OldSource, McpSourceIdentity NewSource,
    IReadOnlyList<McpCount> BySeverity, IReadOnlyList<McpCount> ByEntityKind,
    IReadOnlyList<McpCount> ByChangeKind, IReadOnlyList<McpDomainCount> AffectedDomains);

public sealed record McpSearchChangesRequest(string ReportId)
{
    public string? Text { get; init; }
    public IReadOnlyList<string>? Severities { get; init; }
    public IReadOnlyList<string>? EntityKinds { get; init; }
    public IReadOnlyList<string>? ChangeKinds { get; init; }
    public IReadOnlyList<string>? Confidences { get; init; }
    public IReadOnlyList<string>? Domains { get; init; }
    public int? PageSize { get; init; }
    public string? Cursor { get; init; }
}

public sealed record McpChangeItem(string Id, string EntityPath, string EntityKind, string ChangeKind,
    string Severity, string Confidence, IReadOnlyList<string> Domains);

public sealed record McpAffectedOwnersRequest(string ReportId)
{
    public IReadOnlyList<string>? Severities { get; init; }
    public IReadOnlyList<string>? Domains { get; init; }
    public int? PageSize { get; init; }
    public string? Cursor { get; init; }
}

public sealed record McpAffectedOwner(string OwnerPath, int Total, string HighestSeverity,
    IReadOnlyList<McpCount> ByEntityKind, IReadOnlyList<McpCount> ByConfidence,
    IReadOnlyList<McpDomainCount> Domains);

public sealed record McpDelta(string Field, string? Before, string? After);

public sealed record McpAnnotation(string DomainId, string Confidence, string RuleId, IReadOnlyList<string> Evidence);

public sealed record McpChangeDetails(string Id, string EntityPath, string EntityKind, string ChangeKind,
    string Severity, string Confidence, string RuleCode, string Rationale, IReadOnlyList<McpDelta> Deltas,
    IReadOnlyList<string> RelatedCandidates, IReadOnlyList<McpAnnotation> Annotations, bool Truncated);

public sealed record McpSourceFragmentsRequest(string ReportId, string ChangeId);

public sealed record McpSourceRange(string JsonPointer, int StartLine, int StartColumn, int EndLine, int EndColumn);

public sealed record McpSourceFragmentSide(string State, string? LogicalPath, McpSourceRange? Range,
    string? Content, int OriginalBytes, int EmittedBytes, bool Truncated, IReadOnlyList<string> Limitations);

public sealed record McpSourceFragments(string ChangeId, string RuleCode,
    IReadOnlyList<McpAnnotation> Annotations, McpSourceFragmentSide Old, McpSourceFragmentSide New);

public sealed record McpEntityContextRequest(string ReportId, string EntityPath)
{
    public int? PageSize { get; init; }
    public string? Cursor { get; init; }
}

public sealed record McpExportContextRequest(string ReportId, IReadOnlyList<string> ChangeIds)
{
    public string? FileName { get; init; }
}

public sealed record McpExportedArtifact(string FileName, long ByteLength);
