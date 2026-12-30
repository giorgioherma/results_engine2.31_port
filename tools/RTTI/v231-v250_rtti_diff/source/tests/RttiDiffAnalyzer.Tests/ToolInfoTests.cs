namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ToolInfoTests
{
    [TestMethod]
    public void ExposesExplorerPublicIdentity()
    {
        Assert.AreEqual("RTTI Diff Explorer", ToolInfo.ProductName);
        Assert.AreEqual("RTTIDiffExplorer.Cli", typeof(RttiDiffAnalyzer.Cli.CliApplication).Assembly.GetName().Name);
    }

    [TestMethod]
    public void ExposesInitialSchemaVersions()
    {
        Assert.AreEqual("1.0", ToolInfo.ReportSchemaVersion);
        Assert.AreEqual("red4-rttidumper-json-v1", ToolInfo.AdapterSchemaVersion);
    }
}
