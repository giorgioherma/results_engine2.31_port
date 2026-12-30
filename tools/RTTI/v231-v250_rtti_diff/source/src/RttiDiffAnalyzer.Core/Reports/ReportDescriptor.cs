using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;

namespace RttiDiffAnalyzer.Reports;

public enum ReportIntegrityState
{
    Valid,
    Missing,
    Corrupt,
}

public sealed record ReportDescriptor(
    string DirectoryPath,
    string DisplayName,
    ReportIntegrityState State,
    IReadOnlyList<string> Diagnostics,
    IReadOnlyList<OutputArtifact> Artifacts,
    ToolMetadata? Tool = null,
    InputIdentity? OldSource = null,
    InputIdentity? NewSource = null,
    DateTimeOffset? GeneratedAtUtc = null);
