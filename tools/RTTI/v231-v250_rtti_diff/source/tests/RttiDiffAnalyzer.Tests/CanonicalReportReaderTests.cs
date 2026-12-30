using System.Text.Json.Nodes;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Reports;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class CanonicalReportReaderTests
{
    [TestMethod]
    public async Task ReadsExistingDomainRecordsAndIgnoresUnknownOptionalFields()
    {
        using var fixture = new ReportFixture();
        var directory = await fixture.CreateAsync("report", edit: node =>
        {
            node["future"] = new JsonObject { ["value"] = 42 };
            node["changes"]![0]!["optional"] = true;
        });
        var report = await new CanonicalReportReader().ReadAsync(directory, CancellationToken.None);
        Assert.AreEqual("1.0", report.SchemaVersion);
        Assert.AreEqual("old.zip", report.OldSource.DisplayName);
        Assert.AreEqual("new-content", report.NewSource.ContentHash);
        Assert.AreEqual("RTTI Diff Analyzer", report.Tool.Name);
        Assert.AreEqual(1, report.Summary.Total);
        Assert.AreEqual(ChangeSeverity.Breaking, report.Changes.Single().Severity);
        Assert.AreEqual("before", report.Changes[0].Deltas.Single().OldValue);
        Assert.AreEqual(0, report.Changes[0].RelatedCandidates.Count);
    }

    [DataTestMethod]
    [DataRow("1.1")]
    [DataRow("2.0")]
    [DataRow("1")]
    [DataRow("")]
    public async Task RequiresExactlySchemaOnePointZero(string schema)
    {
        using var fixture = new ReportFixture();
        var directory = await fixture.CreateAsync("schema", edit: node => node["schemaVersion"] = schema);
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => new CanonicalReportReader().ReadAsync(directory, CancellationToken.None));
    }

    [TestMethod]
    public async Task CanonicalArtifactMustBeListedAndVerifiedBeforeDeserialization()
    {
        using var fixture = new ReportFixture();
        var directory = await fixture.CreateAsync("unlisted");
        await fixture.EditManifestAsync(directory, node => node["artifacts"] = new JsonArray());
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => new CanonicalReportReader().ReadAsync(directory, CancellationToken.None));
        directory = await fixture.CreateAsync("tampered");
        await File.AppendAllTextAsync(Path.Combine(directory, "rtti-diff-report.json"), " ");
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => new CanonicalReportReader().ReadAsync(directory, CancellationToken.None));
    }

    [DataTestMethod]
    [DataRow("severity")]
    [DataRow("entityPath")]
    [DataRow("deltas")]
    public async Task MissingRequiredChangeFieldsAreRejected(string property)
    {
        using var fixture = new ReportFixture();
        var directory = await fixture.CreateAsync("missing-field", edit: node => node["changes"]![0]!.AsObject().Remove(property));
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => new CanonicalReportReader().ReadAsync(directory, CancellationToken.None));
    }

    [TestMethod]
    public async Task UnknownEnumValuesAreRejected()
    {
        using var fixture = new ReportFixture();
        var directory = await fixture.CreateAsync("enum", edit: node => node["changes"]![0]!["severity"] = "FutureSeverity");
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => new CanonicalReportReader().ReadAsync(directory, CancellationToken.None));
    }

    [TestMethod]
    public async Task SearchHasOrdinalStableOrderingAndDeterministicCursor()
    {
        using var fixture = new ReportFixture();
        var changes = new[] { Change("z", "a", ChangeKind.Modified), Change("b", "A", ChangeKind.Removed), Change("b", "a", ChangeKind.Added), Change("a", "a", ChangeKind.Added) };
        var report = await ReadChangesAsync(fixture, changes);
        var first = report.Search(new() { PageSize = 2 });
        Assert.IsNull(first.Error);
        Assert.AreEqual(4, first.TotalCount);
        CollectionAssert.AreEqual(new[] { "b", "a" }, first.Items.Select(item => item.Id).ToArray());
        Assert.IsNotNull(first.NextCursor);
        Assert.AreEqual(first.NextCursor, report.Search(new() { PageSize = 2 }).NextCursor);
        var second = report.Search(new() { PageSize = 2, Cursor = first.NextCursor });
        CollectionAssert.AreEqual(new[] { "b", "z" }, second.Items.Select(item => item.Id).ToArray());
        Assert.IsNull(second.NextCursor);
    }

    [TestMethod]
    public async Task SearchCombinesDimensionsWithAndAndValuesWithOr()
    {
        using var fixture = new ReportFixture();
        var report = await ReadChangesAsync(fixture,
        [
            Change("match", "class:Player", severity: ChangeSeverity.Breaking),
            Change("second-value", "class:Player", severity: ChangeSeverity.Compatible),
            Change("severity", "class:Player", severity: ChangeSeverity.Informational),
            Change("confidence", "class:Player") with { Confidence = ChangeConfidence.Low },
            Change("kind", "class:Player", ChangeKind.Removed),
            Change("entity", "class:Player") with { EntityKind = RttiEntityKind.Enum },
            Change("text", "class:Other"),
        ]);
        var page = report.Search(new()
        {
            Text = "PLAYER", Severities = [ChangeSeverity.Breaking, ChangeSeverity.Compatible],
            EntityKinds = [RttiEntityKind.Class], ChangeKinds = [ChangeKind.Modified], Confidences = [ChangeConfidence.High],
        });
        Assert.IsNull(page.Error);
        CollectionAssert.AreEqual(new[] { "match", "second-value" }, page.Items.Select(item => item.Id).ToArray());
    }

    [DataTestMethod]
    [DataRow("class:Player")]
    [DataRow("type")]
    [DataRow("old-marker")]
    [DataRow("new-marker")]
    [DataRow("related-marker")]
    public async Task TextSearchUsesFactualChangeFields(string text)
    {
        using var fixture = new ReportFixture();
        var report = await ReadChangesAsync(fixture, [Change("match", "class:Player") with { Deltas = [new("type", "old-marker", "new-marker")], RelatedCandidates = ["related-marker"], Rationale = "editorial-only" }]);
        Assert.AreEqual("match", report.Search(new() { Text = text }).Items.Single().Id);
        Assert.AreEqual(0, report.Search(new() { Text = "editorial-only" }).Items.Count);
    }

    [TestMethod]
    public async Task DefaultPageSizeIs25AndRequestedSizeIsClampedTo100()
    {
        using var fixture = new ReportFixture();
        var report = await ReadChangesAsync(fixture, Enumerable.Range(0, 120).Select(index => Change(index.ToString(), $"class:{index:D3}")).ToArray());
        Assert.AreEqual(25, report.Search(new()).Items.Count);
        Assert.AreEqual(100, report.Search(new() { PageSize = 1000 }).Items.Count);
        Assert.AreEqual(1, report.Search(new() { PageSize = 0 }).Items.Count);
    }

    [TestMethod]
    public async Task InvalidOrUnrelatedCursorsReturnExplicitQueryError()
    {
        using var fixture = new ReportFixture();
        var report = await ReadChangesAsync(fixture, [Change("a", "A"), Change("b", "B")]);
        foreach (var cursor in new[] { "not-a-cursor", "MQ==", "" })
        {
            var page = report.Search(new() { Cursor = cursor });
            Assert.IsNotNull(page.Error);
            Assert.AreEqual(0, page.Items.Count);
        }
        var valid = report.Search(new() { PageSize = 1 }).NextCursor;
        var unrelated = report.Search(new() { PageSize = 1, Cursor = valid, Text = "other" });
        Assert.IsNotNull(unrelated.Error);
    }

    [TestMethod]
    public async Task CursorCannotBeReusedForDifferentReportSources()
    {
        using var fixture = new ReportFixture();
        var changes = new[] { Change("a", "A"), Change("b", "B") };
        var first = await ReadChangesAsync(fixture, changes);
        var context = ReportTestData.Context() with { Changes = changes, Summary = DiffSummary.Create(changes) };
        context = context with { NewSource = context.NewSource with { ContentHash = "different-source" } };
        var directory = await fixture.CreateAsync("other-sources", context);
        var second = await new CanonicalReportReader().ReadAsync(directory, CancellationToken.None);
        var cursor = first.Search(new() { PageSize = 1 }).NextCursor;
        Assert.IsNotNull(second.Search(new() { PageSize = 1, Cursor = cursor }).Error);
    }
    private static ClassifiedChange Change(string id, string path, ChangeKind kind = ChangeKind.Modified, ChangeSeverity severity = ChangeSeverity.Breaking) =>
        new(id, path, RttiEntityKind.Class, kind, severity, ChangeConfidence.High, "RULE", "Explanation", [], []);

    private static async Task<CanonicalReport> ReadChangesAsync(ReportFixture fixture, ClassifiedChange[] changes)
    {
        var context = ReportTestData.Context() with { Changes = changes, Summary = DiffSummary.Create(changes) };
        var directory = await fixture.CreateAsync(Guid.NewGuid().ToString("N"), context);
        return await new CanonicalReportReader().ReadAsync(directory, CancellationToken.None);
    }
}
