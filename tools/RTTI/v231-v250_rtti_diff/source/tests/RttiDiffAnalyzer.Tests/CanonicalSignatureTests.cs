using RttiDiffAnalyzer.Comparison;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class CanonicalSignatureTests
{
    [TestMethod]
    public void CreatesOwnedSignatureWithOrderedExactTypes()
    {
        var function = new RttiFunction(
            "Apply",
            "Example::Apply;ArrayHandle",
            [new("renamed", "array:handle:gameObject", 128), new("count", "Int32", 0)],
            new RttiReturn("Bool", 64),
            3,
            17);

        Assert.AreEqual(
            "Example::Apply(array:handle:gameObject,Int32)->Bool",
            CanonicalSignature.Create("Example", function));
    }

    [TestMethod]
    public void CreatesGlobalVoidSignatureWithoutParameterNamesOrIndex()
    {
        var first = new RttiFunction("Ping", "Ping", [new("firstName", "CName", 0)], null, 1, 10);
        var second = new RttiFunction("Ping", "PingChanged", [new("otherName", "CName", 128)], null, 2, 999);

        Assert.AreEqual("<global>::Ping(CName)->Void", CanonicalSignature.Create(null, first));
        Assert.AreEqual(CanonicalSignature.Create(null, first), CanonicalSignature.Create(null, second));
    }

    [TestMethod]
    public void DistinguishesOverloadsByOrderedTypes()
    {
        var intOverload = new RttiFunction("Set", "SetInt", [new("value", "Int32", 0)], null, 0, null);
        var floatOverload = new RttiFunction("Set", "SetFloat", [new("value", "Float", 0)], null, 0, null);

        Assert.AreNotEqual(
            CanonicalSignature.Create("Owner", intOverload),
            CanonicalSignature.Create("Owner", floatOverload));
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow(" Int32")]
    [DataRow("Int32 ")]
    public void RejectsInvalidTypeText(string invalidType)
    {
        var function = new RttiFunction("Set", "Set", [new("value", invalidType, 0)], null, 0, null);

        Assert.ThrowsException<ArgumentException>(() => CanonicalSignature.Create("Owner", function));
    }
}
