using RttiDiffAnalyzer.Classification;
using RttiDiffAnalyzer.Comparison;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class SnapshotComparerTests
{
    [TestMethod]
    public void ReportsStructuralAdditionsAndRemovalsWithoutRedundantChildren()
    {
        var oldSnapshot = Snapshot(
            classes:
            [
                Class("Removed", properties: [Property("hidden", "Int32")]),
                Class("Common", properties: [Property("oldProp", "Int32")]),
            ],
            enums:
            [
                new("RemovedEnum", [new("Hidden", 1)]),
                new("CommonEnum", [new("OldMember", 1)]),
            ],
            bitfields:
            [
                new("RemovedBits", [new("Hidden", 0)]),
                new("CommonBits", [new("OldBit", 0)]),
            ]);
        var newSnapshot = Snapshot(
            classes:
            [
                Class("Added", properties: [Property("hidden", "Float")]),
                Class("Common", properties: [Property("newProp", "Float")]),
            ],
            enums:
            [
                new("AddedEnum", [new("Hidden", 2)]),
                new("CommonEnum", [new("NewMember", 2)]),
            ],
            bitfields:
            [
                new("AddedBits", [new("Hidden", 1)]),
                new("CommonBits", [new("NewBit", 1)]),
            ]);

        var changes = SnapshotComparer.CompareStructural(oldSnapshot, newSnapshot);

        CollectionAssert.AreEqual(
            new[]
            {
                "bitfield:AddedBits",
                "bitfield:CommonBits/member:NewBit",
                "bitfield:CommonBits/member:OldBit",
                "bitfield:RemovedBits",
                "class:Added",
                "class:Common/property:newProp",
                "class:Common/property:oldProp",
                "class:Removed",
                "enum:AddedEnum",
                "enum:CommonEnum/member:NewMember",
                "enum:CommonEnum/member:OldMember",
                "enum:RemovedEnum",
            },
            changes.Select(change => change.EntityPath).ToArray());
        Assert.AreEqual("change-731db456bc8ae555", changes.Single(change => change.EntityPath == "class:Added").Id);
        Assert.IsFalse(changes.Any(change => change.EntityPath.Contains("class:Added/property", StringComparison.Ordinal)));
        Assert.IsFalse(changes.Any(change => change.EntityPath.Contains("enum:RemovedEnum/member", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void ReportsCombinedFieldModificationsInFieldOrder()
    {
        var oldSnapshot = Snapshot(classes:
        [
            new("Common", "OldParent", 1, [new("value", "Int32", "OldGroup", 10)], []),
        ]);
        var newSnapshot = Snapshot(classes:
        [
            new("Common", "NewParent", 2, [new("value", "Float", "NewGroup", 20)], []),
        ]);

        var changes = SnapshotComparer.CompareStructural(oldSnapshot, newSnapshot);

        var classChange = changes.Single(change => change.EntityPath == "class:Common");
        CollectionAssert.AreEqual(new[] { "flags", "parent" }, classChange.Deltas.Select(delta => delta.Field).ToArray());
        var propertyChange = changes.Single(change => change.EntityPath == "class:Common/property:value");
        CollectionAssert.AreEqual(new[] { "flags", "group", "type" }, propertyChange.Deltas.Select(delta => delta.Field).ToArray());
        Assert.AreEqual("Int32", propertyChange.Deltas.Single(delta => delta.Field == "type").OldValue);
        Assert.AreEqual("Float", propertyChange.Deltas.Single(delta => delta.Field == "type").NewValue);
    }

    [TestMethod]
    public void ReportsNamedValueChangesAndCategoryTransitions()
    {
        var oldSnapshot = Snapshot(
            enums: [new("StableEnum", [new("Value", 1)]), new("Switch", [new("Old", 0)])],
            bitfields: [new("StableBits", [new("Bit", 1)])]);
        var newSnapshot = Snapshot(
            enums: [new("StableEnum", [new("Value", 2)])],
            bitfields: [new("StableBits", [new("Bit", 3)]), new("Switch", [new("New", 1)])]);

        var changes = SnapshotComparer.CompareStructural(oldSnapshot, newSnapshot);

        var enumChange = changes.Single(change => change.EntityPath == "enum:StableEnum/member:Value");
        Assert.AreEqual("change-37dfb5b71a9acb6b", enumChange.Id);
        Assert.AreEqual("1", enumChange.Deltas.Single().OldValue);
        Assert.AreEqual("2", enumChange.Deltas.Single().NewValue);
        Assert.AreEqual("3", changes.Single(change => change.EntityPath == "bitfield:StableBits/member:Bit").Deltas.Single().NewValue);
        var transition = changes.Single(change => change.EntityPath == "enum:Switch");
        Assert.AreEqual(ChangeKind.Modified, transition.ChangeKind);
        Assert.AreEqual("category", transition.Deltas.Single().Field);
        Assert.AreEqual("Enum", transition.Deltas.Single().OldValue);
        Assert.AreEqual("Bitfield", transition.Deltas.Single().NewValue);
        Assert.AreEqual(3, changes.Count);
    }

    [TestMethod]
    public void IgnoresEnumValueSourceOrderWhenMultisetsMatch()
    {
        var oldSnapshot = Snapshot(enums: [new("Common", [new("Alias", 5), new("Alias", 40), new("Alias", 5)])]);
        var newSnapshot = Snapshot(enums: [new("Common", [new("Alias", 5), new("Alias", 5), new("Alias", 40)])]);

        var changes = SnapshotComparer.CompareStructural(oldSnapshot, newSnapshot);

        Assert.AreEqual(0, changes.Count);
    }

    [TestMethod]
    public void ReportsOneNamedValueChangeForChangedEnumValueMultiset()
    {
        var oldSnapshot = Snapshot(enums: [new("Common", [new("Alias", 5), new("Alias", 40)])]);
        var newSnapshot = Snapshot(enums: [new("Common", [new("Alias", 5), new("Alias", 41)])]);

        var change = SnapshotComparer.CompareStructural(oldSnapshot, newSnapshot).Single();

        Assert.AreEqual("enum:Common/member:Alias", change.EntityPath);
        Assert.AreEqual(ChangeKind.Modified, change.ChangeKind);
        Assert.AreEqual("value", change.Deltas.Single().Field);
        Assert.AreEqual("[5, 40]", change.Deltas.Single().OldValue);
        Assert.AreEqual("[5, 41]", change.Deltas.Single().NewValue);
        var classified = CompatibilityClassifier.Classify([change]).Single();
        Assert.AreEqual("NAMED_VALUE_CHANGED", classified.RuleCode);
        Assert.AreEqual(ChangeSeverity.Breaking, classified.Severity);
    }

    [TestMethod]
    public void DetectsEnumValueMultiplicityChanges()
    {
        var oldSnapshot = Snapshot(enums: [new("Common", [new("Alias", 5), new("Alias", 5)])]);
        var newSnapshot = Snapshot(enums: [new("Common", [new("Alias", 5)])]);

        var change = SnapshotComparer.CompareStructural(oldSnapshot, newSnapshot).Single();

        Assert.AreEqual("enum:Common/member:Alias", change.EntityPath);
        Assert.AreEqual("[5, 5]", change.Deltas.Single().OldValue);
        Assert.AreEqual("5", change.Deltas.Single().NewValue);
    }

    [TestMethod]
    public void KeepsCaseDistinctEnumNamesSeparate()
    {
        var oldSnapshot = Snapshot(enums: [new("Common", [new("alias", 5), new("Alias", 40)])]);
        var newSnapshot = Snapshot(enums: [new("Common", [new("alias", 5), new("Alias", 41)])]);

        var change = SnapshotComparer.CompareStructural(oldSnapshot, newSnapshot).Single();

        Assert.AreEqual("enum:Common/member:Alias", change.EntityPath);
        Assert.AreEqual("40", change.Deltas.Single().OldValue);
        Assert.AreEqual("41", change.Deltas.Single().NewValue);
    }

    [TestMethod]
    public void OutputOrderDoesNotDependOnSourceDictionaryOrder()
    {
        var oldSnapshot = Snapshot(classes: [Class("Zed"), Class("Alpha")]);
        var newSnapshot = Snapshot();

        var changes = SnapshotComparer.CompareStructural(oldSnapshot, newSnapshot);

        CollectionAssert.AreEqual(new[] { "class:Alpha", "class:Zed" }, changes.Select(change => change.EntityPath).ToArray());
    }

    private static RttiSnapshot Snapshot(
        IEnumerable<RttiClass>? classes = null,
        IEnumerable<RttiEnum>? enums = null,
        IEnumerable<RttiBitfield>? bitfields = null) =>
        new(
            (classes ?? []).ToDictionary(item => item.Name, StringComparer.Ordinal),
            (enums ?? []).ToDictionary(item => item.Name, StringComparer.Ordinal),
            (bitfields ?? []).ToDictionary(item => item.Name, StringComparer.Ordinal),
            []);

    private static RttiClass Class(string name, IReadOnlyList<RttiProperty>? properties = null) =>
        new(name, null, 0, properties ?? [], []);

    private static RttiProperty Property(string name, string type) => new(name, type, null, 0);
}
