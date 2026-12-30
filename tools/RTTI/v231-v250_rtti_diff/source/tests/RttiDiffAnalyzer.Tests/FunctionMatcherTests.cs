using RttiDiffAnalyzer.Comparison;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class FunctionMatcherTests
{
    [TestMethod]
    public void ExactSignatureMatchesAndReportsOnlyMetadataChanges()
    {
        var unchanged = Function("Keep", "Keep;Int32", [Parameter("value", "Int32", 1)], "Bool", flags: 3, index: 7, returnFlags: 64);
        var oldChanged = Function("Meta", "MetaOld;Int32", [Parameter("oldName", "Int32", 1)], "Bool", flags: 3, index: 7, returnFlags: 64);
        var newChanged = Function("Meta", "MetaNew;Int32", [Parameter("newName", "Int32", 2)], "Bool", flags: 4, index: 8, returnFlags: 128);

        var result = FunctionMatcher.Match("Owner", [unchanged, oldChanged], [unchanged, newChanged]);

        Assert.AreEqual(2, result.ExactMatches.Count);
        var change = result.Changes.Single();
        Assert.AreEqual(ChangeKind.Modified, change.ChangeKind);
        CollectionAssert.AreEqual(
            new[] { "flags", "fullName", "index", "parameter[0].flags", "parameter[0].name", "return.flags" },
            change.Deltas.Select(delta => delta.Field).ToArray());
        Assert.IsFalse(change.Deltas.Any(delta => delta.Field == "signature"));
    }

    [TestMethod]
    public void UniqueSameNameFunctionsPairAsOneSignatureModification()
    {
        var oldFunction = Function("Convert", "Convert;Int32", [Parameter("value", "Int32")], "Float");
        var newFunction = Function("Convert", "Convert;StringBool", [Parameter("value", "String"), Parameter("strict", "Bool")], "String");

        var result = FunctionMatcher.Match("Owner", [oldFunction], [newFunction]);

        var change = result.Changes.Single();
        Assert.AreEqual(ChangeKind.Modified, change.ChangeKind);
        Assert.AreEqual("class:Owner/function:Owner::Convert(Int32)->Float", change.EntityPath);
        Assert.IsTrue(change.Deltas.Any(delta => delta.Field == "signature" && delta.NewValue == "Owner::Convert(String,Bool)->String"));
        Assert.IsTrue(change.Deltas.Any(delta => delta.Field == "parameters.count" && delta.OldValue == "1" && delta.NewValue == "2"));
        Assert.IsTrue(change.Deltas.Any(delta => delta.Field == "parameter[0].type"));
        Assert.IsTrue(change.Deltas.Any(delta => delta.Field == "return.type"));
    }

    [TestMethod]
    public void ReportsUnmatchedFunctionsAsAddedAndRemoved()
    {
        var result = FunctionMatcher.Match(
            "Owner",
            [Function("Gone", "Gone", [], null)],
            [Function("New", "New", [], null)]);

        CollectionAssert.AreEqual(
            new[] { ChangeKind.Removed, ChangeKind.Added },
            result.Changes.OrderBy(change => change.ChangeKind == ChangeKind.Removed ? 0 : 1).Select(change => change.ChangeKind).ToArray());
        Assert.IsTrue(result.Changes.All(change => change.RelatedCandidates.Count == 0));
    }

    [TestMethod]
    public void DoesNotArbitrarilyPairAmbiguousOverloads()
    {
        var oldFunctions = new[]
        {
            Function("Set", "SetInt", [Parameter("value", "Int32")], null),
            Function("Set", "SetFloat", [Parameter("value", "Float")], null),
        };
        var newFunctions = new[]
        {
            Function("Set", "SetName", [Parameter("value", "CName")], null),
            Function("Set", "SetBool", [Parameter("value", "Bool")], null),
        };

        var result = FunctionMatcher.Match("Owner", oldFunctions, newFunctions);

        Assert.AreEqual(4, result.Changes.Count);
        Assert.IsFalse(result.Changes.Any(change => change.ChangeKind == ChangeKind.Modified));
        Assert.IsTrue(result.Changes.All(change => change.RelatedCandidates.Count == 2));
        foreach (var change in result.Changes)
        {
            CollectionAssert.AreEqual(
                change.RelatedCandidates.OrderBy(item => item, StringComparer.Ordinal).ToArray(),
                change.RelatedCandidates.ToArray());
        }
    }

    [TestMethod]
    public void PairsUnchangedOccurrenceBeforeReportingAdditionalSameSignatureFunction()
    {
        var legacy = Function("GetTextureAtlas", "GetTextureAtlas;;", [], "redResourceReferenceScriptToken", flags: 512, returnFlags: 64);
        var added = Function("GetTextureAtlas", "GetTextureAtlas", [], "redResourceReferenceScriptToken", flags: 1, index: 2147, returnFlags: 64);

        var result = FunctionMatcher.Match("inkMaskWidget", [legacy], [added, legacy]);

        Assert.AreEqual(1, result.ExactMatches.Count);
        Assert.AreSame(legacy, result.ExactMatches[0].OldFunction);
        Assert.AreSame(legacy, result.ExactMatches[0].NewFunction);
        var change = result.Changes.Single();
        Assert.AreEqual(ChangeKind.Added, change.ChangeKind);
        Assert.AreEqual(
            "class:inkMaskWidget/function:inkMaskWidget::GetTextureAtlas()->redResourceReferenceScriptToken",
            change.EntityPath);
        Assert.AreEqual(1, result.Changes.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count());
    }

    [TestMethod]
    public void PairsEqualIdenticalFunctionMultiplicitiesWithoutChanges()
    {
        var function = Function("Read", "Read", [Parameter("slot", "Int32", 1)], "Bool", flags: 3, index: 7, returnFlags: 64);

        var result = FunctionMatcher.Match("Owner", [function, function], [function, function]);

        Assert.AreEqual(2, result.ExactMatches.Count);
        Assert.AreEqual(0, result.Changes.Count);
    }

    [TestMethod]
    public void ReportsOnlyUnmatchedRemovalWhenIdenticalMultiplicityDecreases()
    {
        var function = Function("Read", "Read", [Parameter("slot", "Int32", 1)], "Bool", flags: 3, index: 7, returnFlags: 64);

        var result = FunctionMatcher.Match("Owner", [function, function], [function]);

        Assert.AreEqual(1, result.ExactMatches.Count);
        var change = result.Changes.Single();
        Assert.AreEqual(ChangeKind.Removed, change.ChangeKind);
        Assert.AreEqual("class:Owner/function:Owner::Read(Int32)->Bool", change.EntityPath);
    }

    [TestMethod]
    public void PairsIdenticalMetadataIndependentlyOfInputOrder()
    {
        var legacy = Function("Read", "Read;;", [Parameter("slot", "Int32", 1)], "Bool", flags: 512, returnFlags: 64);
        var previousVariant = Function("Read", "Read;Previous", [Parameter("slot", "Int32", 1)], "Bool", flags: 2, index: 100, returnFlags: 64);
        var newVariant = Function("Read", "Read;New", [Parameter("slot", "Int32", 1)], "Bool", flags: 3, index: 101, returnFlags: 64);

        var result = FunctionMatcher.Match("Owner", [legacy, previousVariant], [newVariant, legacy]);

        Assert.AreEqual(2, result.ExactMatches.Count);
        Assert.IsTrue(result.ExactMatches.Any(pair => ReferenceEquals(pair.OldFunction, legacy) && ReferenceEquals(pair.NewFunction, legacy)));
        var change = result.Changes.Single();
        Assert.AreEqual(ChangeKind.Modified, change.ChangeKind);
        Assert.IsTrue(change.Deltas.Any(delta => delta.Field == "fullName" && delta.OldValue == "Read;Previous" && delta.NewValue == "Read;New"));
    }

    [TestMethod]
    public void AppliesIdenticalOccurrenceMatchingToGlobalFunctions()
    {
        var legacy = Function("Read", "Read;;", [], "Bool", flags: 512, returnFlags: 64);
        var added = Function("Read", "Read", [], "Bool", flags: 1, index: 9, returnFlags: 64);

        var result = FunctionMatcher.Match(null, [legacy], [added, legacy]);

        Assert.AreEqual(1, result.ExactMatches.Count);
        var change = result.Changes.Single();
        Assert.AreEqual(ChangeKind.Added, change.ChangeKind);
        StringAssert.StartsWith(change.EntityPath, "global:");
    }

    [TestMethod]
    public void UsesUniqueIdsForMultipleSameSignatureAdditions()
    {
        var first = Function("Read", "Read;First", [], "Bool", flags: 1, index: 10, returnFlags: 64);
        var second = Function("Read", "Read;Second", [], "Bool", flags: 2, index: 11, returnFlags: 64);

        var result = FunctionMatcher.Match("Owner", [], [first, second]);

        Assert.AreEqual(2, result.Changes.Count);
        Assert.IsTrue(result.Changes.All(change => change.ChangeKind == ChangeKind.Added));
        Assert.AreEqual(1, result.Changes.Select(change => change.EntityPath).Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(2, result.Changes.Select(change => change.Id).Distinct(StringComparer.Ordinal).Count());
    }

    [TestMethod]
    public void UsesUniqueIdsForMultipleIdenticalSameSignatureRemovals()
    {
        var function = Function("Read", "Read", [], "Bool", flags: 1, index: 10, returnFlags: 64);

        var result = FunctionMatcher.Match("Owner", [function, function], []);

        Assert.AreEqual(2, result.Changes.Count);
        Assert.IsTrue(result.Changes.All(change => change.ChangeKind == ChangeKind.Removed));
        Assert.AreEqual(1, result.Changes.Select(change => change.EntityPath).Distinct(StringComparer.Ordinal).Count());
        Assert.AreEqual(2, result.Changes.Select(change => change.Id).Distinct(StringComparer.Ordinal).Count());
    }

    [TestMethod]
    public void SnapshotComparerIncludesOwnedAndGlobalFunctions()
    {
        var oldSnapshot = Snapshot(
            [new("Owner", null, 0, [], [Function("Method", "Method", [], null)])],
            [Function("Global", "Global", [], null)]);
        var newSnapshot = Snapshot(
            [new("Owner", null, 0, [], [Function("Method", "Method", [Parameter("value", "Int32")], null)])],
            [Function("GlobalNew", "GlobalNew", [], null)]);

        var changes = SnapshotComparer.Compare(oldSnapshot, newSnapshot);

        Assert.IsTrue(changes.Any(change => change.EntityPath.StartsWith("class:Owner/function:", StringComparison.Ordinal)));
        Assert.IsTrue(changes.Any(change => change.EntityPath.StartsWith("global:<global>::Global()", StringComparison.Ordinal)));
        Assert.IsTrue(changes.Any(change => change.EntityPath.StartsWith("global:<global>::GlobalNew()", StringComparison.Ordinal)));
    }

    private static RttiSnapshot Snapshot(IEnumerable<RttiClass> classes, IReadOnlyList<RttiFunction> globals) =>
        new(classes.ToDictionary(item => item.Name, StringComparer.Ordinal),
            new Dictionary<string, RttiEnum>(StringComparer.Ordinal),
            new Dictionary<string, RttiBitfield>(StringComparer.Ordinal),
            globals);

    private static RttiParameter Parameter(string name, string type, ulong flags = 0) => new(name, type, flags);

    private static RttiFunction Function(
        string shortName,
        string fullName,
        IReadOnlyList<RttiParameter> parameters,
        string? returnType,
        ulong flags = 0,
        int? index = null,
        ulong returnFlags = 0) =>
        new(shortName, fullName, parameters, returnType is null ? null : new(returnType, returnFlags), flags, index);
}
