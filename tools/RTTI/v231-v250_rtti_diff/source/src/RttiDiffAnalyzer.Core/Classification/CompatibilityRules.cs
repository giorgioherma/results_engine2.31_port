using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Classification;

public static class CompatibilityRules
{
    public const string RuleSetVersion = "1.0";

    internal static IReadOnlyList<CompatibilityRule> Ordered { get; } =
    [
        Rule("AMBIGUOUS_FUNCTION_CHANGE", ChangeSeverity.ReviewRequired, ChangeConfidence.Low,
            change => IsFunction(change) && change.RelatedCandidates.Count > 0,
            "Multiple same-name overload candidates exist, so no signature modification was inferred automatically."),
        Rule("REMOVED_ENTITY", ChangeSeverity.Breaking, ChangeConfidence.High,
            change => change.ChangeKind == ChangeKind.Removed,
            "A previously observable RTTI entity was removed and existing callers or data may depend on it."),
        Rule("CLASS_PARENT_CHANGED", ChangeSeverity.Breaking, ChangeConfidence.High,
            change => change.EntityKind == RttiEntityKind.Class && HasField(change, "parent"),
            "The class parent changed, altering its observable inheritance contract."),
        Rule("PROPERTY_TYPE_CHANGED", ChangeSeverity.Breaking, ChangeConfidence.High,
            change => change.EntityKind == RttiEntityKind.Property && HasField(change, "type"),
            "The property RTTI type changed and consumers compiled or scripted against the old type may fail."),
        Rule("FUNCTION_SIGNATURE_CHANGED", ChangeSeverity.Breaking, ChangeConfidence.High,
            change => IsFunction(change) && change.Deltas.Any(delta => IsSignatureField(delta.Field)),
            "The observable function parameter or return signature changed."),
        Rule("NAMED_VALUE_CHANGED", ChangeSeverity.Breaking, ChangeConfidence.High,
            change => IsNamedMember(change) && HasField(change, "value"),
            "An enum or bitfield member numeric value changed."),
        Rule("TYPE_CATEGORY_CHANGED", ChangeSeverity.ReviewRequired, ChangeConfidence.High,
            change => (change.EntityKind is RttiEntityKind.Enum or RttiEntityKind.Bitfield) && HasField(change, "category"),
            "The RTTI type changed between enum and bitfield categories and requires consumer review."),
        Rule("EXISTING_CLASS_MEMBER_ADDED", ChangeSeverity.ReviewRequired, ChangeConfidence.Medium,
            change => change.ChangeKind == ChangeKind.Added && change.EntityKind is RttiEntityKind.Property or RttiEntityKind.Function,
            "A member was added to an existing class; source usage may remain valid, but layout, serialization, and generator effects are not observable here."),
        Rule("NAMED_MEMBER_ADDED", ChangeSeverity.ReviewRequired, ChangeConfidence.Medium,
            change => change.ChangeKind == ChangeKind.Added && IsNamedMember(change),
            "An enum or bitfield member was added and exhaustive consumers may require review."),
        Rule("INDEX_ONLY_CHANGED", ChangeSeverity.Informational, ChangeConfidence.Low,
            change => change.ChangeKind == ChangeKind.Modified && change.Deltas.Count > 0 && change.Deltas.All(delta => delta.Field == "index"),
            "Only the source registration index changed; no source/API impact is identified from the available RTTI fields."),
        Rule("METADATA_CHANGED", ChangeSeverity.ReviewRequired, ChangeConfidence.Medium,
            change => change.ChangeKind == ChangeKind.Modified && change.Deltas.Count > 0 && change.Deltas.All(delta => IsMetadataField(delta.Field)),
            "Observable RTTI metadata changed and its runtime significance requires review."),
        Rule("TOP_LEVEL_TYPE_ADDED", ChangeSeverity.Compatible, ChangeConfidence.Medium,
            change => change.ChangeKind == ChangeKind.Added && change.EntityKind is RttiEntityKind.Class or RttiEntityKind.Enum or RttiEntityKind.Bitfield,
            "No source/API break was detected in the RTTI fields available to this analyzer; this does not certify ABI or runtime compatibility."),
        Rule("UNIQUE_GLOBAL_FUNCTION_ADDED", ChangeSeverity.Compatible, ChangeConfidence.Medium,
            change => change.ChangeKind == ChangeKind.Added && change.EntityKind == RttiEntityKind.GlobalFunction && change.RelatedCandidates.Count == 0,
            "No source/API break was detected in the RTTI fields available to this analyzer; this does not certify ABI or runtime compatibility."),
        Rule("UNCLASSIFIED_FIELD_CHANGED", ChangeSeverity.ReviewRequired, ChangeConfidence.Low,
            _ => true,
            "The analyzer observed a supported-field change without a more specific rule; manual review is required."),
    ];

    private static CompatibilityRule Rule(
        string code,
        ChangeSeverity severity,
        ChangeConfidence confidence,
        Func<RawChange, bool> matches,
        string rationale) => new(code, severity, confidence, matches, rationale);

    private static bool IsFunction(RawChange change) =>
        change.EntityKind is RttiEntityKind.Function or RttiEntityKind.GlobalFunction;

    private static bool IsNamedMember(RawChange change) =>
        change.EntityKind is RttiEntityKind.EnumMember or RttiEntityKind.BitfieldMember;

    private static bool HasField(RawChange change, string field) =>
        change.Deltas.Any(delta => string.Equals(delta.Field, field, StringComparison.Ordinal));

    private static bool IsSignatureField(string field) =>
        field == "signature" ||
        field == "parameters.count" ||
        field == "return.type" ||
        (field.StartsWith("parameter[", StringComparison.Ordinal) && field.EndsWith("].type", StringComparison.Ordinal));

    private static bool IsMetadataField(string field) =>
        field is "flags" or "fullName" or "group" or "return.flags" ||
        (field.StartsWith("parameter[", StringComparison.Ordinal) &&
         (field.EndsWith("].name", StringComparison.Ordinal) || field.EndsWith("].flags", StringComparison.Ordinal)));
}

internal sealed record CompatibilityRule(
    string Code,
    ChangeSeverity Severity,
    ChangeConfidence Confidence,
    Func<RawChange, bool> Matches,
    string Rationale);
