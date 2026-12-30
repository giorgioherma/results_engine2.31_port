using System.Globalization;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Navigation;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class DomainClassifierTests
{
    [DataTestMethod]
    [DataRow("class:vehicleBaseObject", "Vehicles")]
    [DataRow("class:gamePlayerPuppet", "Player")]
    [DataRow("class:inkWidget", "UI")]
    [DataRow("class:CyberwareSystem", "Cyberware")]
    [DataRow("class:gameCombatState", "Combat")]
    [DataRow("class:HUDController", "UI")]
    public void IdentifierEvidenceProducesExplainableHighConfidenceTags(string path, string domain)
    {
        var annotation = DomainClassifier.Classify(Change(path)).Single();
        Assert.AreEqual(domain, annotation.DomainId);
        Assert.AreEqual(DomainConfidence.High, annotation.Confidence);
        StringAssert.StartsWith(annotation.RuleId, "DOMAIN_");
        Assert.IsTrue(annotation.Evidence.Any(item => item.Contains("entityPath", StringComparison.Ordinal)));
        Assert.IsTrue(annotation.Evidence.All(item => item.Contains("token", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void MultipleTagsAreUniqueAndSortedOrdinally()
    {
        var change = Change("class:PlayerVehicleUICombatCyberware/property:vehicle");
        CollectionAssert.AreEqual(new[] { "Combat", "Cyberware", "Player", "UI", "Vehicles" },
            DomainClassifier.Classify(change).Select(item => item.DomainId).ToArray());
    }

    [TestMethod]
    public void TypeDeltasUseBothSidesAndMediumEvidenceStrength()
    {
        var annotations = DomainClassifier.Classify(Change("class:Example/property:value") with
        {
            Deltas = [new("type", "handle:vehicleBaseObject", "array:PlayerPuppet"),
                new("return.type", null, "CyberwareSystem"), new("parameter[0].type", "inkWidget", null),
                new("parent", "CombatObject", null)],
        });
        CollectionAssert.AreEqual(new[] { "Combat", "Cyberware", "Player", "UI", "Vehicles" },
            annotations.Select(item => item.DomainId).ToArray());
        Assert.IsTrue(annotations.All(item => item.Confidence == DomainConfidence.Medium));
        Assert.IsTrue(annotations.Single(item => item.DomainId == "Vehicles").Evidence[0].Contains("type.old", StringComparison.Ordinal));
        Assert.IsTrue(annotations.Single(item => item.DomainId == "Player").Evidence[0].Contains("type.new", StringComparison.Ordinal));
    }

    [TestMethod]
    public void DeterministicDocumentPathIsLowConfidenceAndStrongestEvidenceWins()
    {
        var annotations = DomainClassifier.Classify(Change("class:Player") with
        {
            Deltas = [new("documentPath", "json/vehicles/vehicle.json", "json/player/Player.json")],
        });
        Assert.AreEqual(DomainConfidence.High, annotations.Single(item => item.DomainId == "Player").Confidence);
        var vehicle = annotations.Single(item => item.DomainId == "Vehicles");
        Assert.AreEqual(DomainConfidence.Low, vehicle.Confidence);
        StringAssert.Contains(vehicle.Evidence[0], "documentPath");
    }

    [TestMethod]
    public void NoMatchProducesExactlyOneExplicitUnknownAndIgnoresEditorialFields()
    {
        var change = Change("class:Example/property:value") with
        {
            Rationale = "Player vehicle UI Cyberware combat",
            RuleCode = "PLAYER_UI",
            RelatedCandidates = ["class:Vehicle"],
            Deltas = [new("flags", "Player", "Combat"), new("group", null, "Cyberware")],
        };
        var annotation = DomainClassifier.Classify(change).Single();
        Assert.AreEqual("Unknown", annotation.DomainId);
        Assert.AreEqual(DomainConfidence.Low, annotation.Confidence);
        Assert.AreEqual("DOMAIN_NO_RULE_MATCH", annotation.RuleId);
        StringAssert.Contains(annotation.Evidence.Single(), "No rule matched");
    }

    [DataTestMethod]
    [DataRow("class:GuidBuilder")]
    [DataRow("class:MultiplayerConfig")]
    [DataRow("class:Displayer")]
    public void SubstringsInsideUnrelatedWordsDoNotMatch(string path) =>
        Assert.AreEqual("Unknown", DomainClassifier.Classify(Change(path)).Single().DomainId);

    [TestMethod]
    public void HostileAndLargeEvidenceIsBoundedAndIndependentOfCultureOrDeltaOrder()
    {
        var change = Change("class:Vehicle</script>\u0022\n" + new string('x', 3000)) with
        {
            Deltas = Enumerable.Range(0, 30)
                .Select(index => new FieldDelta($"parameter[{index}].type", "PlayerPuppet", "UIWidget")).ToArray(),
        };
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var first = DomainClassifier.Classify(change);
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var second = DomainClassifier.Classify(change with { Deltas = change.Deltas.Reverse().ToArray() });
            CollectionAssert.AreEqual(first.Select(Describe).ToArray(), second.Select(Describe).ToArray());
            Assert.IsTrue(first.All(item => item.Evidence.Count is > 0 and <= 8));
            Assert.IsTrue(first.SelectMany(item => item.Evidence).All(item => item.Length <= 256));
        }
        finally { CultureInfo.CurrentCulture = originalCulture; }
    }

    private static string Describe(DomainAnnotation annotation) =>
        $"{annotation.DomainId}|{annotation.Confidence}|{annotation.RuleId}|{string.Join("|", annotation.Evidence)}";

    internal static ClassifiedChange Change(string path, string id = "test") =>
        new(id, path, RttiEntityKind.Class, ChangeKind.Modified, ChangeSeverity.Breaking,
            ChangeConfidence.High, "RULE", "Explanation", [], []);
}
