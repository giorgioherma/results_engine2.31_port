using System.Security.Cryptography;
using System.Text;

namespace RttiDiffAnalyzer.Model;

public enum RttiEntityKind
{
    Class,
    Property,
    Function,
    GlobalFunction,
    Enum,
    Bitfield,
    EnumMember,
    BitfieldMember,
}

public enum ChangeKind
{
    Added,
    Removed,
    Modified,
    Ambiguous,
}

public enum ChangeSeverity
{
    Breaking,
    ReviewRequired,
    Compatible,
    Informational,
}

public enum ChangeConfidence
{
    High,
    Medium,
    Low,
}

public sealed record FieldDelta(string Field, string? OldValue, string? NewValue);

public sealed record RawChange(
    string Id,
    string EntityPath,
    RttiEntityKind EntityKind,
    ChangeKind ChangeKind,
    IReadOnlyList<FieldDelta> Deltas,
    IReadOnlyList<string> RelatedCandidates)
{
    public static string CreateId(
        RttiEntityKind entityKind,
        string entityPath,
        ChangeKind changeKind)
    {
        var identity = $"{entityKind}\n{entityPath}\n{changeKind}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(identity));
        return $"change-{Convert.ToHexString(hash).ToLowerInvariant()[..16]}";
    }
}

public sealed record ClassifiedChange(
    string Id,
    string EntityPath,
    RttiEntityKind EntityKind,
    ChangeKind ChangeKind,
    ChangeSeverity Severity,
    ChangeConfidence Confidence,
    string RuleCode,
    string Rationale,
    IReadOnlyList<FieldDelta> Deltas,
    IReadOnlyList<string> RelatedCandidates);
