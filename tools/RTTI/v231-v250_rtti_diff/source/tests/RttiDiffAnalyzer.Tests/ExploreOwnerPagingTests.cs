using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ExploreOwnerPagingTests
{
    [DataTestMethod]
    [DataRow("class:Player/property:health", "class:Player")]
    [DataRow("class:Player/function:Heal()->Void", "class:Player")]
    [DataRow("enum:Mode/member:Fast", "enum:Mode")]
    [DataRow("bitfield:Flags/member:Visible", "bitfield:Flags")]
    [DataRow("global:Print(String)->Void", "global:Print(String)->Void")]
    public void OwnerPathUsesCanonicalTopLevelIdentity(string entityPath, string expected)
    {
        Assert.AreEqual(expected, ExploreOwnerPath.From(entityPath));
    }

    [TestMethod]
    public void HighestSeverityUsesCompatibilityPriority()
    {
        Assert.AreEqual(ChangeSeverity.Breaking, ExploreSeverity.Highest([
            ChangeSeverity.Compatible, ChangeSeverity.Breaking, ChangeSeverity.ReviewRequired]));
    }
}
