using System.Text;
using System.Text.Json;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class JsonAndManifestWriterTests
{
    [TestMethod]
    public async Task JsonReportHasCanonicalContractAndIsByteDeterministic()
    {
        var context = ReportTestData.Context();
        var writer = new JsonReportWriter();

        var first = await WriteAsync(writer, context);
        var second = await WriteAsync(writer, context);

        CollectionAssert.AreEqual(first, second);
        using var document = JsonDocument.Parse(first);
        var root = document.RootElement;
        CollectionAssert.AreEqual(
            new[] { "schemaVersion", "tool", "sources", "summary", "changes" },
            root.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.AreEqual("1.0", root.GetProperty("schemaVersion").GetString());
        CollectionAssert.AreEqual(
            new[] { "name", "version", "ruleSetVersion" },
            root.GetProperty("tool").EnumerateObject().Select(property => property.Name).ToArray());
        CollectionAssert.AreEqual(
            new[] { "old", "new" },
            root.GetProperty("sources").EnumerateObject().Select(property => property.Name).ToArray());
        var oldSource = root.GetProperty("sources").GetProperty("old");
        CollectionAssert.AreEqual(
            new[] { "displayName", "declaredLabel", "labelVerified", "sourceKind", "containerHash", "contentHash", "adapterSchemaVersion" },
            oldSource.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.IsFalse(oldSource.GetProperty("labelVerified").GetBoolean());
        Assert.IsFalse(Encoding.UTF8.GetString(first).Contains("C:\\", StringComparison.Ordinal));
        Assert.AreEqual(1, root.GetProperty("summary").GetProperty("total").GetInt32());
        var change = root.GetProperty("changes")[0];
        CollectionAssert.AreEqual(
            new[] { "id", "entityPath", "entityKind", "changeKind", "severity", "confidence", "ruleCode", "rationale", "deltas", "relatedCandidates" },
            change.EnumerateObject().Select(property => property.Name).ToArray());
        Assert.AreEqual("before", change.GetProperty("deltas")[0].GetProperty("oldValue").GetString());
        Assert.AreEqual("after", change.GetProperty("deltas")[0].GetProperty("newValue").GetString());
        Assert.IsFalse(root.TryGetProperty("generatedAtUtc", out _));
    }

    [TestMethod]
    public async Task ManifestContainsVolatileRunDataAndNonRecursiveArtifactInventory()
    {
        var context = ReportTestData.Context();
        var artifacts = new[]
        {
            new OutputArtifact("rtti-diff-report.json", 123, new string('a', 64)),
            new OutputArtifact("rtti-diff-report.html", 456, new string('b', 64)),
        };
        var writer = new ManifestWriter();
        await using var stream = new MemoryStream();

        await writer.WriteAsync(stream, context, artifacts, CancellationToken.None);

        using var document = JsonDocument.Parse(stream.ToArray());
        var root = document.RootElement;
        Assert.AreEqual(context.Metrics.StartedAtUtc, root.GetProperty("generatedAtUtc").GetDateTimeOffset());
        Assert.AreEqual(context.Metrics.DurationMilliseconds, root.GetProperty("durationMilliseconds").GetInt64());
        Assert.AreEqual(2, root.GetProperty("artifacts").GetArrayLength());
        Assert.IsFalse(root.GetProperty("artifacts").EnumerateArray().Any(item => item.GetProperty("fileName").GetString() == writer.FileName));
        Assert.AreEqual(JsonValueKind.Null, root.GetProperty("sources").GetProperty("old").GetProperty("containerHash").ValueKind);
        Assert.AreEqual("old-content", root.GetProperty("sources").GetProperty("old").GetProperty("contentHash").GetString());
    }

    [TestMethod]
    public void PublicJsonSchemaIsValidJsonAndPinsVersion()
    {
        var schemaPath = Path.Combine(AppContext.BaseDirectory, "rtti-diff-report.schema.json");
        using var document = JsonDocument.Parse(File.ReadAllBytes(schemaPath));
        Assert.AreEqual("https://json-schema.org/draft/2020-12/schema", document.RootElement.GetProperty("$schema").GetString());
        Assert.AreEqual("1.0", document.RootElement.GetProperty("properties").GetProperty("schemaVersion").GetProperty("const").GetString());
    }

    private static async Task<byte[]> WriteAsync(IReportWriter writer, ReportContext context)
    {
        await using var stream = new MemoryStream();
        await writer.WriteAsync(stream, context, CancellationToken.None);
        return stream.ToArray();
    }
}

internal static class ReportTestData
{
    public static ReportContext Context()
    {
        var change = new ClassifiedChange(
            "change-test",
            "class:Example/property:value",
            RttiEntityKind.Property,
            ChangeKind.Modified,
            ChangeSeverity.Breaking,
            ChangeConfidence.High,
            "PROPERTY_TYPE_CHANGED",
            "A property type changed.",
            [new("type", "before", "after")],
            []);
        var oldSource = new InputIdentity("old.zip", "2.31", false, DumpSourceKind.Zip, null, "old-content", ToolInfo.AdapterSchemaVersion);
        var newSource = new InputIdentity("new.zip", "2.5", false, DumpSourceKind.Zip, "new-container", "new-content", ToolInfo.AdapterSchemaVersion);
        return new(
            oldSource,
            newSource,
            DiffSummary.Create([change]),
            [change],
            new("RTTI Diff Analyzer", "0.1.0", "1.0"),
            new(new DateTimeOffset(2026, 10, 27, 12, 0, 0, TimeSpan.Zero), 321),
            new HashSet<ReportFormat> { ReportFormat.Json, ReportFormat.Html });
    }
}
