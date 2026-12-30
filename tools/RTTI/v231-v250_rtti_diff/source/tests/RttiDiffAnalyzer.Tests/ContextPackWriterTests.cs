using System.Text;
using System.Text.Json;
using RttiDiffAnalyzer.Context;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Reports;
using RttiDiffAnalyzer.SourceEvidence;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ContextPackWriterTests
{
    [TestMethod]
    public async Task WritesDeterministicBoundedContextWithVersionsEvidenceAndUnavailableSourceFallback()
    {
        using var fixture = new ReportFixture();
        var change = Change("change-player", "class:Player/property:health") with
        {
            Deltas = [new("type", "Int32", "Float")],
        };
        var context = ReportTestData.Context() with
        {
            Changes = [change],
            Summary = DiffSummary.Create([change]),
            OldSource = ReportTestData.Context().OldSource with { DisplayName = @"C:\private\old.json" },
        };
        var report = await ReadAsync(fixture, context);
        var selection = new ContextSelection(["change-player"]);

        var first = await WriteAsync(report, selection);
        var second = await WriteAsync(report, selection);

        CollectionAssert.AreEqual(first, second);
        Assert.IsTrue(first.Length < ContextPackWriter.MaximumSerializedBytes);
        var json = Encoding.UTF8.GetString(first);
        Assert.IsFalse(json.Contains(@"C:\private", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(json.Contains("globals.json", StringComparison.Ordinal));
        using var document = JsonDocument.Parse(first);
        var root = document.RootElement;
        Assert.AreEqual("1.0", root.GetProperty("schemaVersion").GetString());
        Assert.AreEqual("1.0", root.GetProperty("reportSchemaVersion").GetString());
        Assert.AreEqual("0.1.0", root.GetProperty("tool").GetProperty("version").GetString());
        Assert.AreEqual("1.0", root.GetProperty("tool").GetProperty("ruleSetVersion").GetString());
        Assert.AreEqual("1.0", root.GetProperty("navigation").GetProperty("schemaVersion").GetString());
        Assert.AreEqual("1.0", root.GetProperty("navigation").GetProperty("rulePackVersion").GetString());
        var packed = root.GetProperty("changes")[0];
        Assert.AreEqual("change-player", packed.GetProperty("id").GetString());
        Assert.AreEqual("Player", packed.GetProperty("annotations")[0].GetProperty("domainId").GetString());
        StringAssert.Contains(packed.GetProperty("annotations")[0].GetProperty("evidence")[0].GetString()!, "entityPath");
        Assert.IsFalse(packed.GetProperty("fragments").GetProperty("old").GetProperty("available").GetBoolean());
        StringAssert.Contains(packed.GetProperty("fragments").GetProperty("old").GetProperty("reason").GetString()!, "canonical report");
    }

    [TestMethod]
    public void RawCallerTextCannotBeInjectedAsVerifiedSource()
    {
        var fragmentParameters = typeof(ContextSourceFragments).GetConstructors().Single().GetParameters();

        Assert.IsTrue(fragmentParameters.All(parameter => parameter.ParameterType == typeof(VerifiedSourceFragment)));
        Assert.IsFalse(typeof(VerifiedSourceFragment).GetConstructors().Any(constructor => constructor.IsPublic));
        Assert.IsFalse(typeof(ContextSelection).GetProperties().Any(property => property.PropertyType == typeof(string)));
    }

    [TestMethod]
    public async Task RejectsUnknownOrExcessSelectionsAndNeverWritesAnOversizePartialPack()
    {
        using var fixture = new ReportFixture();
        var changes = Enumerable.Range(0, 101).Select(index =>
            Change($"change-{index:D3}", $"class:Player{index:D3}")).ToArray();
        var report = await ReadAsync(fixture, ReportTestData.Context() with
        {
            Changes = changes, Summary = DiffSummary.Create(changes),
        });
        await Assert.ThrowsExceptionAsync<ArgumentOutOfRangeException>(() =>
            WriteAsync(report, new ContextSelection(changes.Select(item => item.Id).ToArray())));
        await Assert.ThrowsExceptionAsync<KeyNotFoundException>(() =>
            WriteAsync(report, new ContextSelection(["missing-change"])));

        var huge = Enumerable.Range(0, 100).Select(index =>
            Change($"large-{index:D3}", $"class:Player{index:D3}") with { Rationale = new string('x', 16_000) }).ToArray();
        var hugeReport = await ReadAsync(fixture, ReportTestData.Context() with
        {
            Changes = huge, Summary = DiffSummary.Create(huge),
        });
        await using var destination = new MemoryStream();
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => new ContextPackWriter().WriteAsync(
            hugeReport, new ContextSelection(huge.Select(item => item.Id).ToArray()), destination, CancellationToken.None));
        Assert.AreEqual(0, destination.Length);
    }

    private static ClassifiedChange Change(string id, string path) => new(
        id, path, RttiEntityKind.Property, ChangeKind.Modified, ChangeSeverity.Breaking,
        ChangeConfidence.High, "PROPERTY_TYPE_CHANGED", "A property type changed.", [], []);

    private static async Task<CanonicalReport> ReadAsync(ReportFixture fixture, ReportContext context)
    {
        var directory = await fixture.CreateAsync(Guid.NewGuid().ToString("N"), context);
        return await new CanonicalReportReader().ReadAsync(directory, CancellationToken.None);
    }

    private static async Task<byte[]> WriteAsync(CanonicalReport report, ContextSelection selection)
    {
        await using var output = new MemoryStream();
        await new ContextPackWriter().WriteAsync(report, selection, output, CancellationToken.None);
        return output.ToArray();
    }
}
