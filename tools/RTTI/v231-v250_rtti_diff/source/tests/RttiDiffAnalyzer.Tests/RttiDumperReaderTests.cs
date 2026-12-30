using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Parsing;
using RttiDiffAnalyzer.Tests.Support;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class RttiDumperReaderTests
{
    [TestMethod]
    public async Task LoadsAllSupportedEntitiesAndPreservesMetadata()
    {
        var source = await DumpFixtureBuilder.OpenFixtureAsync("minimal-old");

        var result = await RttiDumperReader.LoadAsync(source, "Cyberpunk 2077 test", CancellationToken.None);

        var type = result.Snapshot.Classes["SyntheticNode"];
        Assert.AreEqual("SyntheticBase", type.Parent);
        Assert.AreEqual(2UL, type.Flags);
        Assert.AreEqual("Synthetic:Order=10", type.Properties.Single().Group);
        Assert.AreEqual(6_694_125_569UL, type.Properties.Single().Flags);
        var function = type.Functions.Single();
        Assert.AreEqual(7, function.Index);
        Assert.AreEqual(33_286UL, function.Flags);
        Assert.AreEqual(128UL, function.Parameters.Single().Flags);
        Assert.AreEqual(64UL, function.Return!.Flags);
        Assert.AreEqual(-1L, result.Snapshot.Enums["SyntheticMode"].Members[0].Value);
        Assert.AreEqual(2L, result.Snapshot.Bitfields["SyntheticFlags"].Members[1].Value);
        Assert.AreEqual("SyntheticGlobal", result.Snapshot.GlobalFunctions.Single().ShortName);
        Assert.AreEqual("Cyberpunk 2077 test", result.Identity.DeclaredLabel);
        Assert.IsFalse(result.Identity.LabelVerified);
        Assert.AreEqual(ToolInfo.AdapterSchemaVersion, result.Identity.AdapterSchemaVersion);
        Assert.IsFalse(Path.IsPathRooted(result.Identity.DisplayName));
    }

    [TestMethod]
    public async Task TreatsAbsentOptionalArraysAsEmpty()
    {
        var source = CompleteSource(("json/classes/Plain.json", "{\"name\":\"Plain\",\"flags\":0}"));

        var result = await RttiDumperReader.LoadAsync(source, null, CancellationToken.None);

        Assert.AreEqual(0, result.Snapshot.Classes["Plain"].Properties.Count);
        Assert.AreEqual(0, result.Snapshot.Classes["Plain"].Functions.Count);
    }

    [TestMethod]
    public async Task CollapsesMetadataIdenticalDuplicatePropertiesAndPreservesOrder()
    {
        var source = CompleteSource((
            "json/classes/A.json",
            "{\"name\":\"A\",\"flags\":0,\"props\":[{\"name\":\"before\",\"type\":\"Int32\",\"flags\":1},{\"name\":\"debugName\",\"type\":\"String\",\"group\":\"Debug\",\"flags\":7},{\"name\":\"debugName\",\"type\":\"String\",\"group\":\"Debug\",\"flags\":7},{\"name\":\"debugName\",\"type\":\"String\",\"group\":\"Debug\",\"flags\":7},{\"name\":\"after\",\"type\":\"Bool\",\"flags\":2}]}"));

        var result = await RttiDumperReader.LoadAsync(source, null, CancellationToken.None);

        var properties = result.Snapshot.Classes["A"].Properties;
        CollectionAssert.AreEqual(new[] { "before", "debugName", "after" }, properties.Select(property => property.Name).ToArray());
        Assert.AreEqual(3, properties.Count);
        Assert.AreEqual("String", properties[1].Type);
        Assert.AreEqual("Debug", properties[1].Group);
        Assert.AreEqual(7UL, properties[1].Flags);
    }

    [DataTestMethod]
    [DataRow("{\"name\":\"value\",\"type\":\"CName\",\"flags\":1}")]
    [DataRow("{\"name\":\"value\",\"type\":\"String\",\"group\":\"\",\"flags\":1}")]
    [DataRow("{\"name\":\"value\",\"type\":\"String\",\"flags\":2}")]
    public async Task RejectsSameNamePropertiesWithConflictingMetadata(string conflictingProperty)
    {
        var source = CompleteSource((
            "json/classes/A.json",
            "{\"name\":\"A\",\"flags\":0,\"props\":[{\"name\":\"value\",\"type\":\"String\",\"flags\":1}," + conflictingProperty + "]}"));

        var exception = await Assert.ThrowsExceptionAsync<RttiSchemaException>(
            () => RttiDumperReader.LoadAsync(source, null, CancellationToken.None));

        StringAssert.Contains(exception.Message, "json/classes/A.json");
        StringAssert.Contains(exception.Message, "value");
        StringAssert.Contains(exception.Message, "conflicting metadata");
    }

    [TestMethod]
    public async Task PreservesCaseDistinctPropertyNames()
    {
        var source = CompleteSource((
            "json/classes/A.json",
            "{\"name\":\"A\",\"flags\":0,\"props\":[{\"name\":\"density\",\"type\":\"Float\",\"flags\":0},{\"name\":\"Density\",\"type\":\"Float\",\"flags\":0}]}"));

        var result = await RttiDumperReader.LoadAsync(source, null, CancellationToken.None);

        CollectionAssert.AreEqual(
            new[] { "density", "Density" },
            result.Snapshot.Classes["A"].Properties.Select(property => property.Name).ToArray());
    }

    [TestMethod]
    public async Task LoadsRepeatedEnumNamesAndPreservesEveryPair()
    {
        var source = CompleteSource((
            "json/enums/E.json",
            "{\"name\":\"E\",\"members\":[{\"name\":\"Alias\",\"value\":5},{\"name\":\"Alias\",\"value\":40},{\"name\":\"Alias\",\"value\":5}]}"));

        var result = await RttiDumperReader.LoadAsync(source, null, CancellationToken.None);

        var members = result.Snapshot.Enums["E"].Members;
        CollectionAssert.AreEqual(new[] { "Alias", "Alias", "Alias" }, members.Select(member => member.Name).ToArray());
        CollectionAssert.AreEqual(new long[] { 5, 40, 5 }, members.Select(member => member.Value).ToArray());
    }

    [TestMethod]
    public async Task PreservesCaseDistinctEnumMemberNames()
    {
        var source = CompleteSource((
            "json/enums/E.json",
            "{\"name\":\"E\",\"members\":[{\"name\":\"alias\",\"value\":5},{\"name\":\"Alias\",\"value\":40}]}"));

        var result = await RttiDumperReader.LoadAsync(source, null, CancellationToken.None);

        CollectionAssert.AreEqual(
            new[] { "alias", "Alias" },
            result.Snapshot.Enums["E"].Members.Select(member => member.Name).ToArray());
    }

    [TestMethod]
    public async Task RejectsDuplicateBitfieldMemberNames()
    {
        var source = CompleteSource((
            "json/bitfields/B.json",
            "{\"name\":\"B\",\"members\":[{\"name\":\"Flag\",\"bit\":1},{\"name\":\"Flag\",\"bit\":2}]}"));

        var exception = await Assert.ThrowsExceptionAsync<RttiSchemaException>(
            () => RttiDumperReader.LoadAsync(source, null, CancellationToken.None));

        StringAssert.Contains(exception.Message, "json/bitfields/B.json");
        StringAssert.Contains(exception.Message, "Flag");
    }

    [TestMethod]
    public async Task RejectsMissingRequiredRoot()
    {
        var source = DumpFixtureBuilder.FromDocuments(
            ("json/classes/A.json", "{\"name\":\"A\",\"flags\":0}"),
            ("json/enums/E.json", "{\"name\":\"E\",\"members\":[]}"),
            ("json/globals.json", "{\"funcs\":[]}"));

        await AssertSchemaFailureAsync(source, "json/bitfields");
    }

    [DataTestMethod]
    [DataRow("json/classes/A.json", "not-json")]
    [DataRow("json/classes/A.json", "[]")]
    [DataRow("json/classes/A.json", "{\"name\":7,\"flags\":0}")]
    public async Task RejectsMalformedRootOrWrongFieldShape(string path, string json)
    {
        var source = CompleteSource((path, json));

        await AssertSchemaFailureAsync(source, path);
    }

    [TestMethod]
    public async Task RejectsDuplicateEntityName()
    {
        var source = DumpFixtureBuilder.FromDocuments(
            ("json/classes/Dup.json", "{\"name\":\"Dup\",\"flags\":0}"),
            ("json/classes/Dup.json", "{\"name\":\"Dup\",\"flags\":0}"),
            ("json/enums/E.json", "{\"name\":\"E\",\"members\":[]}"),
            ("json/bitfields/B.json", "{\"name\":\"B\",\"members\":[]}"),
            ("json/globals.json", "{\"funcs\":[]}"));

        await AssertSchemaFailureAsync(source, "json/classes/Dup.json");
    }

    [TestMethod]
    public async Task RejectsFilenameNameDisagreement()
    {
        var source = CompleteSource(("json/classes/FileName.json", "{\"name\":\"OtherName\",\"flags\":0}"));

        await AssertSchemaFailureAsync(source, "json/classes/FileName.json");
    }

    [TestMethod]
    public async Task RejectsUnknownCategory()
    {
        var source = CompleteSource(("json/unknown/Thing.json", "{}"));

        await AssertSchemaFailureAsync(source, "json/unknown/Thing.json");
    }

    [TestMethod]
    public async Task RejectsJsonNestingDeeperThan64()
    {
        var nested = new string('[', 65) + new string(']', 65);
        var source = CompleteSource(("json/classes/A.json", nested));

        await AssertSchemaFailureAsync(source, "json/classes/A.json");
    }

    private static IRttiDocumentSource CompleteSource(params (string Path, string Json)[] replacements)
    {
        var documents = new List<(string Path, string Json)>
        {
            ("json/classes/A.json", "{\"name\":\"A\",\"flags\":0}"),
            ("json/enums/E.json", "{\"name\":\"E\",\"members\":[]}"),
            ("json/bitfields/B.json", "{\"name\":\"B\",\"members\":[]}"),
            ("json/globals.json", "{\"funcs\":[]}"),
        };

        foreach (var replacement in replacements)
        {
            documents.RemoveAll(document => document.Path == replacement.Path);
            documents.Add(replacement);
        }

        return DumpFixtureBuilder.FromDocuments([.. documents]);
    }

    private static async Task AssertSchemaFailureAsync(IRttiDocumentSource source, string expectedPath)
    {
        var exception = await Assert.ThrowsExceptionAsync<RttiSchemaException>(
            () => RttiDumperReader.LoadAsync(source, null, CancellationToken.None));
        StringAssert.Contains(exception.Message, expectedPath);
        StringAssert.Contains(exception.Message, ToolInfo.AdapterSchemaVersion);
    }
}
