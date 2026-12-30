using System.Text;
using System.Text.Json;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class NavigationReportWriterTests
{
    [TestMethod]
    public async Task WritesIndependentVersionsAndChangeIdsWithoutChangingCanonicalRecords()
    {
        var context = ReportTestData.Context();
        var change = DomainClassifierTests.Change("class:PlayerVehicle", "change-player");
        context = context with { Changes = [change], Summary = DiffSummary.Create([change]) };
        var canonicalBefore = await WriteAsync(new JsonReportWriter(), context);
        var bytes = await WriteAsync(new NavigationReportWriter(), context);
        using var document = JsonDocument.Parse(bytes);
        var root = document.RootElement;
        CollectionAssert.AreEqual(new[] { "schemaVersion", "rulePackVersion", "changes" },
            root.EnumerateObject().Select(item => item.Name).ToArray());
        Assert.AreEqual("1.0", root.GetProperty("schemaVersion").GetString());
        Assert.AreEqual("1.0", root.GetProperty("rulePackVersion").GetString());
        var entry = root.GetProperty("changes")[0];
        Assert.AreEqual("change-player", entry.GetProperty("changeId").GetString());
        var tags = entry.GetProperty("annotations");
        CollectionAssert.AreEqual(new[] { "Player", "Vehicles" },
            tags.EnumerateArray().Select(item => item.GetProperty("domainId").GetString()).ToArray());
        Assert.AreEqual("High", tags[0].GetProperty("confidence").GetString());
        Assert.IsTrue(tags[0].GetProperty("evidence").GetArrayLength() > 0);
        Assert.IsFalse(string.IsNullOrEmpty(tags[0].GetProperty("ruleId").GetString()));
        CollectionAssert.AreEqual(canonicalBefore, await WriteAsync(new JsonReportWriter(), context));
        using var canonical = JsonDocument.Parse(canonicalBefore);
        Assert.IsFalse(canonical.RootElement.GetProperty("changes")[0].TryGetProperty("annotations", out _));
    }

    [TestMethod]
    public async Task OutputIsByteDeterministicAcrossInputOrderAndVolatileMetrics()
    {
        var changes = new[]
        {
            DomainClassifierTests.Change("class:Vehicle", "b"),
            DomainClassifierTests.Change("class:Player", "z"),
            DomainClassifierTests.Change("class:Player", "a"),
            DomainClassifierTests.Change("class:Player", "removed") with { ChangeKind = ChangeKind.Removed },
        };
        var context = ReportTestData.Context() with { Changes = changes, Summary = DiffSummary.Create(changes) };
        var first = await WriteAsync(new NavigationReportWriter(), context);
        var second = await WriteAsync(new NavigationReportWriter(), context with
        {
            Changes = changes.Reverse().ToArray(), Metrics = new(DateTimeOffset.UtcNow, 9000),
        });
        CollectionAssert.AreEqual(first, second);
        using var document = JsonDocument.Parse(first);
        CollectionAssert.AreEqual(new[] { "removed", "a", "z", "b" },
            document.RootElement.GetProperty("changes").EnumerateArray()
                .Select(item => item.GetProperty("changeId").GetString()).ToArray());
    }

    [TestMethod]
    public async Task HostileIdsAndEvidenceRemainJsonData()
    {
        const string hostile = "</script><script>alert(1)</script>\u0022\n";
        var change = DomainClassifierTests.Change("class:Vehicle" + hostile, hostile);
        var bytes = await WriteAsync(new NavigationReportWriter(), ReportTestData.Context() with { Changes = [change] });
        using var document = JsonDocument.Parse(bytes);
        Assert.AreEqual(hostile, document.RootElement.GetProperty("changes")[0].GetProperty("changeId").GetString());
        Assert.IsFalse(Encoding.UTF8.GetString(bytes).Contains("</script>", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task EmptyChangesProduceAnEmptyNavigationArray()
    {
        using var document = JsonDocument.Parse(await WriteAsync(new NavigationReportWriter(),
            ReportTestData.Context() with { Changes = [] }));
        Assert.AreEqual(0, document.RootElement.GetProperty("changes").GetArrayLength());
    }

    [TestMethod]
    public async Task PreCancellationDoesNotWrite()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await using var destination = new MemoryStream();
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            new NavigationReportWriter().WriteAsync(destination, ReportTestData.Context(), cancellation.Token));
        Assert.AreEqual(0L, destination.Length);
    }

    private static async Task<byte[]> WriteAsync(IReportWriter writer, ReportContext context)
    {
        await using var destination = new MemoryStream();
        await writer.WriteAsync(destination, context, CancellationToken.None);
        return destination.ToArray();
    }
}
