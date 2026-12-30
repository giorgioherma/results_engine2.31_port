using RttiDiffAnalyzer.Classification;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class CompatibilityClassifierTests
{
    [TestMethod]
    public void AppliesEveryExplicitRuleWithPinnedSeverityAndConfidence()
    {
        var cases = new[]
        {
            Case(Change(RttiEntityKind.Class, ChangeKind.Removed), "REMOVED_ENTITY", ChangeSeverity.Breaking, ChangeConfidence.High),
            Case(Change(RttiEntityKind.Class, ChangeKind.Modified, Delta("parent", "A", "B")), "CLASS_PARENT_CHANGED", ChangeSeverity.Breaking, ChangeConfidence.High),
            Case(Change(RttiEntityKind.Property, ChangeKind.Modified, Delta("type", "Int32", "Float")), "PROPERTY_TYPE_CHANGED", ChangeSeverity.Breaking, ChangeConfidence.High),
            Case(Change(RttiEntityKind.Function, ChangeKind.Modified, Delta("parameter[0].type", "Int32", "Float")), "FUNCTION_SIGNATURE_CHANGED", ChangeSeverity.Breaking, ChangeConfidence.High),
            Case(Change(RttiEntityKind.EnumMember, ChangeKind.Modified, Delta("value", "1", "2")), "NAMED_VALUE_CHANGED", ChangeSeverity.Breaking, ChangeConfidence.High),
            Case(Change(RttiEntityKind.Enum, ChangeKind.Modified, Delta("category", "Enum", "Bitfield")), "TYPE_CATEGORY_CHANGED", ChangeSeverity.ReviewRequired, ChangeConfidence.High),
            Case(Change(RttiEntityKind.Property, ChangeKind.Added), "EXISTING_CLASS_MEMBER_ADDED", ChangeSeverity.ReviewRequired, ChangeConfidence.Medium),
            Case(Change(RttiEntityKind.BitfieldMember, ChangeKind.Added), "NAMED_MEMBER_ADDED", ChangeSeverity.ReviewRequired, ChangeConfidence.Medium),
            Case(Change(RttiEntityKind.Function, ChangeKind.Modified, Delta("flags", "1", "2")), "METADATA_CHANGED", ChangeSeverity.ReviewRequired, ChangeConfidence.Medium),
            Case(Change(RttiEntityKind.Function, ChangeKind.Removed, related: ["Owner::Set(Float)->Void"]), "AMBIGUOUS_FUNCTION_CHANGE", ChangeSeverity.ReviewRequired, ChangeConfidence.Low),
            Case(Change(RttiEntityKind.Class, ChangeKind.Added), "TOP_LEVEL_TYPE_ADDED", ChangeSeverity.Compatible, ChangeConfidence.Medium),
            Case(Change(RttiEntityKind.GlobalFunction, ChangeKind.Added), "UNIQUE_GLOBAL_FUNCTION_ADDED", ChangeSeverity.Compatible, ChangeConfidence.Medium),
            Case(Change(RttiEntityKind.Function, ChangeKind.Modified, Delta("index", "1", "2")), "INDEX_ONLY_CHANGED", ChangeSeverity.Informational, ChangeConfidence.Low),
            Case(Change(RttiEntityKind.Class, ChangeKind.Modified, Delta("futureField", "a", "b")), "UNCLASSIFIED_FIELD_CHANGED", ChangeSeverity.ReviewRequired, ChangeConfidence.Low),
        };

        foreach (var item in cases)
        {
            var classified = CompatibilityClassifier.Classify([item.Change]).Single();
            Assert.AreEqual(item.RuleCode, classified.RuleCode, item.RuleCode);
            Assert.AreEqual(item.Severity, classified.Severity, item.RuleCode);
            Assert.AreEqual(item.Confidence, classified.Confidence, item.RuleCode);
            Assert.IsFalse(string.IsNullOrWhiteSpace(classified.Rationale), item.RuleCode);
        }

        Assert.AreEqual("1.0", CompatibilityRules.RuleSetVersion);
    }

    [TestMethod]
    public void EveryChangeReceivesExactlyOneRuleAndPreservesFacts()
    {
        var raw = Change(RttiEntityKind.Class, ChangeKind.Modified, Delta("futureField", "old", "new"));

        var classified = CompatibilityClassifier.Classify([raw]).Single();

        Assert.AreEqual(raw.Id, classified.Id);
        Assert.AreEqual(raw.EntityPath, classified.EntityPath);
        Assert.AreSame(raw.Deltas, classified.Deltas);
        Assert.AreSame(raw.RelatedCandidates, classified.RelatedCandidates);
        Assert.AreEqual("UNCLASSIFIED_FIELD_CHANGED", classified.RuleCode);
    }

    [TestMethod]
    public void CompatibleRationaleStatesItsEvidenceLimits()
    {
        var raw = Change(RttiEntityKind.Enum, ChangeKind.Added);

        var classified = CompatibilityClassifier.Classify([raw]).Single();

        StringAssert.Contains(classified.Rationale, "source/API");
        StringAssert.Contains(classified.Rationale, "does not certify ABI or runtime compatibility");
        Assert.IsFalse(classified.Rationale.Contains("ABI compatible", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(classified.Rationale.Contains("runtime compatible", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void RemovalWithoutAmbiguityRemainsBreaking()
    {
        var raw = Change(RttiEntityKind.Function, ChangeKind.Removed);

        var classified = CompatibilityClassifier.Classify([raw]).Single();

        Assert.AreEqual("REMOVED_ENTITY", classified.RuleCode);
        Assert.AreEqual(ChangeSeverity.Breaking, classified.Severity);
    }

    private static (RawChange Change, string RuleCode, ChangeSeverity Severity, ChangeConfidence Confidence) Case(
        RawChange change,
        string ruleCode,
        ChangeSeverity severity,
        ChangeConfidence confidence) => (change, ruleCode, severity, confidence);

    private static RawChange Change(
        RttiEntityKind kind,
        ChangeKind changeKind,
        FieldDelta? delta = null,
        IReadOnlyList<string>? related = null)
    {
        var path = $"test:{kind}";
        return new(
            RawChange.CreateId(kind, path, changeKind),
            path,
            kind,
            changeKind,
            delta is null ? [] : [delta],
            related ?? []);
    }

    private static FieldDelta Delta(string field, string? oldValue, string? newValue) => new(field, oldValue, newValue);
}
