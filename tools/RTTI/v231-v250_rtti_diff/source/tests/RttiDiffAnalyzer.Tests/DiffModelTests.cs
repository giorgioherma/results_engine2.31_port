using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class DiffModelTests
{
    [TestMethod]
    public void CreatesStableChangeIdentifierFromPublicIdentity()
    {
        Assert.AreEqual(
            "change-913f1874206b4f94",
            RawChange.CreateId(RttiEntityKind.Property, "class:Foo/property:bar", ChangeKind.Modified));
    }
}
