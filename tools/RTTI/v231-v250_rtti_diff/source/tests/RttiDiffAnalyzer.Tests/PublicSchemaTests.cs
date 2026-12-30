using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using RttiDiffAnalyzer.Context;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Tests.Support;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class PublicSchemaTests
{
    [TestMethod]
    public async Task GeneratedPublicArtifactsValidateAgainstAllFourPackagedSchemas()
    {
        var context = ReportTestData.Context();
        var report = await WriteAsync((stream, token) => new JsonReportWriter().WriteAsync(stream, context, token));
        var navigation = await WriteAsync((stream, token) => new NavigationReportWriter().WriteAsync(stream, context, token));
        var contextPack = await WriteAsync((stream, token) => new ContextPackWriter().WriteAsync(
            ReadCanonicalReportAsync(context).GetAwaiter().GetResult(),
            new ContextSelection([context.Changes[0].Id]), stream, token));
        var artifact = new OutputArtifact("rtti-diff-report.json", report.Length,
            Convert.ToHexString(SHA256.HashData(report)).ToLowerInvariant());
        var manifest = await WriteAsync((stream, token) => new ManifestWriter().WriteAsync(stream, context, [artifact], token));

        AssertValid(report, "rtti-diff-report.schema.json");
        AssertValid(manifest, "rtti-diff-manifest.schema.json");
        AssertValid(navigation, "rtti-diff-navigation.schema.json");
        AssertValid(contextPack, "rtti-context-pack.schema.json");
    }

    [TestMethod]
    public async Task MissingRequiredFieldAndWrongSchemaVersionAreRejected()
    {
        var bytes = await WriteAsync((stream, token) => new JsonReportWriter().WriteAsync(stream, ReportTestData.Context(), token));
        var schema = ReadSchema("rtti-diff-report.schema.json");
        var missing = JsonNode.Parse(bytes)!.AsObject();
        missing.Remove("changes");
        var wrongVersion = JsonNode.Parse(bytes)!.AsObject();
        wrongVersion["schemaVersion"] = "2.0";

        Assert.IsTrue(OwnedJsonSchemaValidator.Validate(missing, schema).Count > 0);
        Assert.IsTrue(OwnedJsonSchemaValidator.Validate(wrongVersion, schema).Count > 0);
    }

    [TestMethod]
    public void SchemasContainNoPrivateExamplesAndUnknownKeywordsFailClosed()
    {
        foreach (var path in SchemaNames().Select(name => Path.Combine(AppContext.BaseDirectory, name)))
        {
            var text = File.ReadAllText(path);
            Assert.IsFalse(text.Contains(@"C:\", StringComparison.OrdinalIgnoreCase));
            Assert.IsFalse(text.Contains("file://", StringComparison.OrdinalIgnoreCase));
        }

        var unsupported = JsonNode.Parse("{\"type\":\"object\",\"futureKeyword\":true}")!;
        Assert.ThrowsException<NotSupportedException>(() => OwnedJsonSchemaValidator.Validate(new JsonObject(), unsupported));
    }

    private static void AssertValid(byte[] artifact, string schemaName)
    {
        var errors = OwnedJsonSchemaValidator.Validate(JsonNode.Parse(artifact)!, ReadSchema(schemaName));
        Assert.AreEqual(0, errors.Count, string.Join(Environment.NewLine, errors));
    }

    private static JsonNode ReadSchema(string name) => JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name)))!;

    private static IReadOnlyList<string> SchemaNames() =>
    [
        "rtti-diff-report.schema.json",
        "rtti-diff-manifest.schema.json",
        "rtti-diff-navigation.schema.json",
        "rtti-context-pack.schema.json",
    ];

    private static async Task<byte[]> WriteAsync(Func<Stream, CancellationToken, Task> write)
    {
        await using var stream = new MemoryStream();
        await write(stream, CancellationToken.None);
        return stream.ToArray();
    }

    private static async Task<RttiDiffAnalyzer.Reports.CanonicalReport> ReadCanonicalReportAsync(ReportContext context)
    {
        using var fixture = new ReportFixture();
        var directory = await fixture.CreateAsync(Guid.NewGuid().ToString("N"), context);
        return await new RttiDiffAnalyzer.Reports.CanonicalReportReader().ReadAsync(directory, CancellationToken.None);
    }

}
