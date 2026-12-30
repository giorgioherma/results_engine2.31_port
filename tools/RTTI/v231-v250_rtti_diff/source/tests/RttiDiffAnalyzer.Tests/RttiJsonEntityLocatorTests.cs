using System.Text;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.SourceEvidence;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class RttiJsonEntityLocatorTests
{
    [TestMethod]
    public void LocatesTopLevelClassAsTheExactRootRangeWithOneBasedCoordinates()
    {
        const string json = "{\n  \"name\": \"Vehicle\",\n  \"flags\": 0,\n  \"props\": [],\n  \"funcs\": []\n}";

        var result = RttiJsonEntityLocator.Locate(
            Change("class:Vehicle", RttiEntityKind.Class),
            "json/classes/Vehicle.json",
            Encoding.UTF8.GetBytes(json));

        Assert.AreEqual(SourceLocationState.Exact, result.State);
        Assert.AreEqual("json/classes/Vehicle.json", result.LogicalPath);
        Assert.AreEqual(new SourceRange(string.Empty, 1, 1, 6, 2), result.Range);
    }

    [TestMethod]
    public void LocatesPropertyObjectByExactOrdinalName()
    {
        const string json = """
            {
              "name": "Vehicle",
              "flags": 0,
              "props": [
                {
                  "type": "Float",
                  "name": "speed",
                  "flags": 0
                }
              ],
              "funcs": []
            }
            """;

        var result = Locate("class:Vehicle/property:speed", RttiEntityKind.Property, "json/classes/Vehicle.json", json);

        Assert.AreEqual(SourceLocationState.Exact, result.State);
        Assert.AreEqual(new SourceRange("/props/0", 5, 5, 9, 6), result.Range);
    }

    [TestMethod]
    public void MatchesFunctionOverloadByCanonicalSignatureRatherThanFirstShortName()
    {
        const string json = """
            {
              "name": "Vehicle",
              "flags": 0,
              "props": [],
              "funcs": [
                { "fullName": "Vehicle::Run;Int32", "shortName": "Run", "flags": 0, "params": [{ "type": "Int32", "name": "value", "flags": 0 }] },
                { "fullName": "Vehicle::Run;Float", "shortName": "Run", "flags": 0, "params": [{ "type": "Float", "name": "value", "flags": 0 }] }
              ]
            }
            """;

        var result = Locate(
            "class:Vehicle/function:Vehicle::Run(Float)->Void",
            RttiEntityKind.Function,
            "json/classes/Vehicle.json",
            json);

        Assert.AreEqual(SourceLocationState.Exact, result.State);
        Assert.AreEqual("/funcs/1", result.Range?.JsonPointer);
        Assert.AreEqual(7, result.Range?.StartLine);
    }

    [TestMethod]
    public void DuplicateFunctionSignaturesAreAmbiguousAndNeverSelectTheFirstCandidate()
    {
        const string json = """
            {
              "name": "Vehicle",
              "flags": 0,
              "props": [],
              "funcs": [
                { "fullName": "Vehicle::Run;Float", "shortName": "Run", "flags": 0, "params": [{ "type": "Float", "name": "a", "flags": 0 }] },
                { "fullName": "Vehicle::Run;Float", "shortName": "Run", "flags": 0, "params": [{ "type": "Float", "name": "b", "flags": 0 }] }
              ]
            }
            """;

        var result = Locate(
            "class:Vehicle/function:Vehicle::Run(Float)->Void",
            RttiEntityKind.Function,
            "json/classes/Vehicle.json",
            json);

        Assert.AreEqual(SourceLocationState.Ambiguous, result.State);
        Assert.IsNull(result.Range);
    }

    [DataTestMethod]
    [DataRow("enum:Mode/member:Fast", RttiEntityKind.EnumMember, "json/enums/Mode.json", "enum", "/members/1")]
    [DataRow("bitfield:Flags/member:Fast", RttiEntityKind.BitfieldMember, "json/bitfields/Flags.json", "bitfield", "/members/1")]
    public void LocatesEnumAndBitfieldMembers(
        string entityPath,
        RttiEntityKind entityKind,
        string logicalPath,
        string category,
        string expectedPointer)
    {
        var valueField = category == "enum" ? "value" : "bit";
        var json = $$"""
            {
              "name": "{{(category == "enum" ? "Mode" : "Flags")}}",
              "members": [
                { "name": "Slow", "{{valueField}}": 0 },
                { "name": "Fast", "{{valueField}}": 1 }
              ]
            }
            """;

        var result = Locate(entityPath, entityKind, logicalPath, json);

        Assert.AreEqual(SourceLocationState.Exact, result.State);
        Assert.AreEqual(expectedPointer, result.Range?.JsonPointer);
    }

    [TestMethod]
    public void LocatesGlobalFunctionByCanonicalSignature()
    {
        const string json = """
            {
              "funcs": [
                { "fullName": "Ping", "shortName": "Ping", "return": { "type": "Bool", "flags": 0 }, "flags": 0 }
              ]
            }
            """;

        var result = Locate(
            "global:<global>::Ping()->Bool",
            RttiEntityKind.GlobalFunction,
            "json/globals.json",
            json);

        Assert.AreEqual(SourceLocationState.Exact, result.State);
        Assert.AreEqual("/funcs/0", result.Range?.JsonPointer);
    }

    [TestMethod]
    public void ProvenDocumentWithoutUniqueMemberReturnsDocumentOnly()
    {
        const string json = "{\"name\":\"Vehicle\",\"flags\":0,\"props\":[],\"funcs\":[]}";

        var result = Locate(
            "class:Vehicle/property:missing",
            RttiEntityKind.Property,
            "json/classes/Vehicle.json",
            json);

        Assert.AreEqual(SourceLocationState.DocumentOnly, result.State);
        Assert.AreEqual("json/classes/Vehicle.json", result.LogicalPath);
        Assert.IsNull(result.Range);
    }

    [TestMethod]
    public void MalformedOrContractInvalidJsonReturnsInvalidDocumentWithoutRange()
    {
        var malformed = Locate(
            "class:Vehicle/property:speed",
            RttiEntityKind.Property,
            "json/classes/Vehicle.json",
            "{not-json");
        var wrongOwner = Locate(
            "class:Vehicle/property:speed",
            RttiEntityKind.Property,
            "json/classes/Vehicle.json",
            "{\"name\":\"Other\",\"flags\":0,\"props\":[],\"funcs\":[]}");

        Assert.AreEqual(SourceLocationState.InvalidDocument, malformed.State);
        Assert.AreEqual(SourceLocationState.InvalidDocument, wrongOwner.State);
        Assert.IsNull(malformed.Range);
        Assert.IsNull(wrongOwner.Range);
    }

    [DataTestMethod]
    [DataRow("class:Vehicle/property:speed", RttiEntityKind.Property, "json/classes/Vehicle.json", "{\"name\":\"Vehicle\",\"flags\":0,\"props\":[{\"name\":\"speed\",\"flags\":0}],\"funcs\":[]}")]
    [DataRow("class:Vehicle/function:Vehicle::Run()->Void", RttiEntityKind.Function, "json/classes/Vehicle.json", "{\"name\":\"Vehicle\",\"flags\":0,\"props\":[],\"funcs\":[{\"shortName\":\"Run\",\"fullName\":\"Vehicle::Run\"}]}")]
    [DataRow("enum:Mode/member:Fast", RttiEntityKind.EnumMember, "json/enums/Mode.json", "{\"name\":\"Mode\",\"members\":[{\"name\":\"Fast\"}]}")]
    [DataRow("bitfield:Flags/member:Fast", RttiEntityKind.BitfieldMember, "json/bitfields/Flags.json", "{\"name\":\"Flags\",\"members\":[{\"name\":\"Fast\"}]}")]
    public void MatchingButAdapterIncompleteEntityIsInvalidDocument(
        string entityPath,
        RttiEntityKind entityKind,
        string logicalPath,
        string json)
    {
        var result = Locate(entityPath, entityKind, logicalPath, json);

        Assert.AreEqual(SourceLocationState.InvalidDocument, result.State);
        Assert.IsNull(result.Range);
    }

    private static SourceLocation Locate(
        string entityPath,
        RttiEntityKind entityKind,
        string logicalPath,
        string json) => RttiJsonEntityLocator.Locate(
            Change(entityPath, entityKind),
            logicalPath,
            Encoding.UTF8.GetBytes(json));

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
