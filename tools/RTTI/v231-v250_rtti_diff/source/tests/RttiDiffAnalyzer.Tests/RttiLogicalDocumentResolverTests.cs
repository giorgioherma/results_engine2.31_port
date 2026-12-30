using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.SourceEvidence;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class RttiLogicalDocumentResolverTests
{
    [DataTestMethod]
    [DataRow("class:Vehicle", RttiEntityKind.Class, "json/classes/Vehicle.json")]
    [DataRow("class:Vehicle/property:speed", RttiEntityKind.Property, "json/classes/Vehicle.json")]
    [DataRow("class:Vehicle/function:Vehicle::Drive(Float)->Void", RttiEntityKind.Function, "json/classes/Vehicle.json")]
    [DataRow("enum:Mode", RttiEntityKind.Enum, "json/enums/Mode.json")]
    [DataRow("enum:Mode/member:Fast", RttiEntityKind.EnumMember, "json/enums/Mode.json")]
    [DataRow("bitfield:Flags", RttiEntityKind.Bitfield, "json/bitfields/Flags.json")]
    [DataRow("bitfield:Flags/member:Visible", RttiEntityKind.BitfieldMember, "json/bitfields/Flags.json")]
    [DataRow("global:<global>::Ping()->Void", RttiEntityKind.GlobalFunction, "json/globals.json")]
    public void ResolvesCanonicalEntityToSupportedLogicalDocument(
        string entityPath,
        RttiEntityKind entityKind,
        string expected)
    {
        Assert.AreEqual(expected, RttiLogicalDocumentResolver.Resolve(Change(entityPath, entityKind)));
    }

    [DataTestMethod]
    [DataRow("future:opaque/path", RttiEntityKind.Class)]
    [DataRow("class:", RttiEntityKind.Class)]
    [DataRow("class:Vehicle/member:wrong", RttiEntityKind.Property)]
    [DataRow("class:Unsafe/Name", RttiEntityKind.Class)]
    [DataRow("enum:Mode/property:wrong", RttiEntityKind.EnumMember)]
    [DataRow("global:", RttiEntityKind.GlobalFunction)]
    public void RefusesMalformedFutureOrContradictoryPaths(string entityPath, RttiEntityKind entityKind)
    {
        Assert.IsNull(RttiLogicalDocumentResolver.Resolve(Change(entityPath, entityKind)));
    }

    private static ClassifiedChange Change(string entityPath, RttiEntityKind entityKind) => new(
        "change-id",
        entityPath,
        entityKind,
        ChangeKind.Modified,
        ChangeSeverity.ReviewRequired,
        ChangeConfidence.High,
        "RULE",
        "Rationale",
        [],
        []);
}
