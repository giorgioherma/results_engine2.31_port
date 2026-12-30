using System.Text.Json;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.SourceEvidence;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ExplorePresenterTests
{
    [TestMethod]
    public void Empty_state_explains_catalog_and_external_report_options()
    {
        var view = new RecordingExploreView();

        _ = new ExplorePresenter(view);

        StringAssert.Contains(view.State!.Message, "Reports");
        StringAssert.Contains(view.State.Message, "Open report set");
    }

    [TestMethod]
    public async Task OpensAReportAsProjectedPagesOfAtMost100Changes()
    {
        using var fixture = new ReportFixture();
        var changes = Enumerable.Range(0, 120).Select(index =>
            Change($"change-{index:D3}", $"class:Player{index:D3}")).ToArray();
        var directory = await CreateReportAsync(fixture, changes);
        var view = new RecordingExploreView();
        var presenter = new ExplorePresenter(view);

        await presenter.OpenAsync(directory, CancellationToken.None);

        Assert.AreEqual(120, view.State!.TotalCount);
        Assert.AreEqual(100, view.State.Items.Count);
        Assert.IsTrue(view.State.CanNextPage);
        Assert.IsFalse(view.State.CanPreviousPage);
        Assert.IsFalse(typeof(ExploreViewState).GetProperties().Any(property =>
            property.PropertyType.Name.Contains("CanonicalReport", StringComparison.Ordinal) ||
            property.PropertyType.Name.Contains("ClassifiedChange", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task CombinesFactualDomainAndConfidenceFilters()
    {
        using var fixture = new ReportFixture();
        var changes = new[]
        {
            Change("player", "class:PlayerVehicle/property:health"),
            Change("vehicle-low", "class:Vehicle/property:speed") with { Confidence = ChangeConfidence.Low },
            Change("other", "class:Inventory/property:weight"),
        };
        var directory = await CreateReportAsync(fixture, changes);
        var view = new RecordingExploreView();
        var presenter = new ExplorePresenter(view);
        await presenter.OpenAsync(directory, CancellationToken.None);

        presenter.SetQuery(new ExploreQuery
        {
            Text = "health",
            DomainIds = ["Player"],
            Confidences = [ChangeConfidence.High],
        });

        CollectionAssert.AreEqual(new[] { "player" }, view.State!.Items.Select(item => item.Id).ToArray());
        CollectionAssert.Contains(view.State.Items[0].Domains.ToArray(), "Player");
    }

    [TestMethod]
    public async Task SelectionSurvivesCompatibleRerenderAndPreviousNextCrossPageBoundaries()
    {
        using var fixture = new ReportFixture();
        var changes = Enumerable.Range(0, 102).Select(index =>
            Change($"change-{index:D3}", $"class:Player{index:D3}")).ToArray();
        var view = new RecordingExploreView();
        var presenter = new ExplorePresenter(view);
        await presenter.OpenAsync(await CreateReportAsync(fixture, changes), CancellationToken.None);

        Assert.IsTrue(presenter.Select("change-099"));
        presenter.SetQuery(new ExploreQuery { Text = "Player" });
        Assert.AreEqual("change-099", view.State!.SelectedChangeId);
        Assert.IsTrue(presenter.SelectNext());
        Assert.AreEqual("change-100", view.State.SelectedChangeId);
        Assert.AreEqual(1, view.State.PageIndex);
        Assert.IsTrue(presenter.SelectPrevious());
        Assert.AreEqual("change-099", view.State.SelectedChangeId);
        Assert.AreEqual(0, view.State.PageIndex);
    }

    [TestMethod]
    public async Task InspectorUsesNormalizedDeltasAndExplicitMissingSourceFallback()
    {
        using var fixture = new ReportFixture();
        var change = Change("selected", "class:Player/property:health") with
        {
            RuleCode = "PROPERTY_TYPE_CHANGED",
            Deltas = [new("type", "Int32", "Float"), new("metadata.flags", "1", "3")],
        };
        var view = new RecordingExploreView();
        var presenter = new ExplorePresenter(view);
        await presenter.OpenAsync(await CreateReportAsync(fixture, [change]), CancellationToken.None);

        Assert.IsTrue(presenter.Select("selected"));

        var detail = view.State!.Selected!;
        var typeDelta = detail.Deltas.Single(delta => delta.Field == "type");
        Assert.AreEqual("Int32", typeDelta.Before);
        Assert.AreEqual("Float", typeDelta.After);
        Assert.IsNull(detail.OldSourceFragment);
        Assert.IsNull(detail.NewSourceFragment);
        StringAssert.Contains(detail.SourceAvailabilityMessage, "Exact source lines are unavailable");
        Assert.AreEqual("class:Player/property:health", presenter.CopySelected(ExploreCopyField.EntityPath));
        Assert.AreEqual("PROPERTY_TYPE_CHANGED", presenter.CopySelected(ExploreCopyField.RuleCode));
    }

    [TestMethod]
    public async Task ExportsOnlyTheSelectedStableChangeAsABoundedContextPack()
    {
        using var fixture = new ReportFixture();
        var view = new RecordingExploreView();
        var presenter = new ExplorePresenter(view);
        await presenter.OpenAsync(await CreateReportAsync(fixture,
            [Change("first", "class:Player"), Change("second", "class:Vehicle")]), CancellationToken.None);
        Assert.IsTrue(presenter.Select("second"));
        await using var output = new MemoryStream();

        await presenter.WriteSelectedContextAsync(output, CancellationToken.None);

        using var document = JsonDocument.Parse(output.ToArray());
        Assert.AreEqual(1, document.RootElement.GetProperty("changes").GetArrayLength());
        Assert.AreEqual("second", document.RootElement.GetProperty("changes")[0].GetProperty("id").GetString());
        Assert.IsTrue(view.State!.CanExportContext);
    }

    [TestMethod]
    public async Task ExposesOnlyTheSelectedCanonicalChangeAndVisibleOrder()
    {
        using var fixture = new ReportFixture();
        var view = new RecordingExploreView();
        var presenter = new ExplorePresenter(view);
        await presenter.OpenAsync(await CreateReportAsync(fixture,
            [Change("first", "class:Player"), Change("second", "class:Vehicle")]), CancellationToken.None);

        Assert.IsTrue(presenter.Select("second"));

        Assert.IsNotNull(presenter.CurrentSelection);
        Assert.AreEqual("second", presenter.CurrentSelection.Change.Id);
        CollectionAssert.AreEqual(new[] { "first", "second" },
            presenter.CurrentSelection.VisibleChanges.Select(change => change.Id).ToArray());
    }

    [TestMethod]
    public async Task VerifiedExportFailureKeepsNormalizedContextWithStructuredUnavailability()
    {
        using var fixture = new ReportFixture();
        var view = new RecordingExploreView();
        var presenter = new ExplorePresenter(view, evidenceResolver:
            (_, _, _) => throw new IOException(@"C:\private\locked.zip"));
        await presenter.OpenAsync(await CreateReportAsync(fixture,
            [Change("selected", "class:Player/property:health")]), CancellationToken.None);
        Assert.IsTrue(presenter.Select("selected"));
        await using var output = new MemoryStream();

        await presenter.WriteSelectedContextAsync(output, CancellationToken.None);

        using var document = JsonDocument.Parse(output.ToArray());
        var packed = document.RootElement.GetProperty("changes")[0];
        Assert.AreEqual("Before", packed.GetProperty("deltas")[0].GetProperty("oldValue").GetString());
        var old = packed.GetProperty("fragments").GetProperty("old");
        Assert.IsFalse(old.GetProperty("available").GetBoolean());
        StringAssert.Contains(old.GetProperty("reason").GetString()!, SourceLocationState.SourceUnavailable.ToString());
        Assert.IsFalse(System.Text.Encoding.UTF8.GetString(output.ToArray()).Contains(@"C:\private", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task NativeStateExposesOnlyPresentHumanizedFacetsLikeHtmlAndSummaryCounts()
    {
        using var fixture = new ReportFixture();
        var changes = new[]
        {
            Change("class", "class:Player") with { EntityKind = RttiEntityKind.Class, Severity = ChangeSeverity.Breaking },
            Change("enum", "enum:VehicleMode") with { EntityKind = RttiEntityKind.Enum, ChangeKind = ChangeKind.Added, Severity = ChangeSeverity.Compatible, Confidence = ChangeConfidence.Medium },
            Change("bits", "bitfield:UIFlags/member:Visible") with { EntityKind = RttiEntityKind.BitfieldMember, ChangeKind = ChangeKind.Removed, Severity = ChangeSeverity.ReviewRequired, Confidence = ChangeConfidence.Low },
        };
        var view = new RecordingExploreView();
        var presenter = new ExplorePresenter(view);

        await presenter.OpenAsync(await CreateReportAsync(fixture, changes), CancellationToken.None);

        Assert.IsTrue(view.State!.Facets.Severities.All(item => item.Count > 0));
        Assert.IsTrue(view.State.Facets.EntityKinds.All(item => item.Count > 0));
        Assert.IsTrue(view.State.Facets.ChangeKinds.All(item => item.Count > 0));
        Assert.IsTrue(view.State.Facets.Confidences.All(item => item.Count > 0));
        Assert.IsTrue(view.State.Facets.Domains.All(item => item.Count > 0));
        CollectionAssert.AreEquivalent(new[] { "Breaking", "Compatible", "Review required" }, view.State.Facets.Severities.Select(item => item.Label).ToArray());
        CollectionAssert.AreEquivalent(new[] { "Class", "Enum", "Bitfield member" }, view.State.Facets.EntityKinds.Select(item => item.Label).ToArray());
        CollectionAssert.AreEquivalent(new[] { "Modified", "Added", "Removed" }, view.State.Facets.ChangeKinds.Select(item => item.Label).ToArray());
        CollectionAssert.AreEquivalent(new[] { "High", "Medium", "Low" }, view.State.Facets.Confidences.Select(item => item.Label).ToArray());
        Assert.AreEqual(3, view.State.Summary.Total);
        Assert.AreEqual(1, view.State.Summary.Breaking);
        Assert.AreEqual(1, view.State.Summary.ReviewRequired);
        Assert.AreEqual(1, view.State.Summary.Compatible);
        Assert.AreEqual(0, view.State.Summary.Informational);
    }

    [TestMethod]
    public async Task GroupedModePagesStableOwnerSummariesAndSelectedOwnerChanges()
    {
        using var fixture = new ReportFixture();
        var changes = Enumerable.Range(0, 230).Select(index =>
            Change($"change-{index:D3}", $"class:Owner{index:D3}/property:value")).ToArray();
        var view = new RecordingExploreView();
        var presenter = new ExplorePresenter(view);
        await presenter.OpenAsync(await CreateReportAsync(fixture, changes), CancellationToken.None);

        presenter.SetViewMode(ExploreViewMode.Grouped);

        Assert.AreEqual(100, view.State!.Owners.Count);
        Assert.AreEqual(230, view.State.OwnerTotalCount);
        Assert.AreEqual(3, view.State.OwnerPageCount);
        Assert.AreEqual("class:Owner000", view.State.Owners[0].OwnerPath);
        Assert.IsTrue(presenter.SelectOwner("class:Owner101"));
        Assert.AreEqual("class:Owner101", view.State.SelectedOwnerPath);
        Assert.AreEqual(1, view.State.Items.Count);
        Assert.AreEqual("change-101", view.State.Items[0].Id);
    }

    private static ClassifiedChange Change(string id, string path) => new(
        id, path, RttiEntityKind.Property, ChangeKind.Modified, ChangeSeverity.Breaking,
        ChangeConfidence.High, "RULE", "Factual explanation.", [new("type", "Before", "After")], []);

    private static async Task<string> CreateReportAsync(ReportFixture fixture, ClassifiedChange[] changes)
    {
        var context = ReportTestData.Context() with { Changes = changes, Summary = DiffSummary.Create(changes) };
        return await fixture.CreateAsync(Guid.NewGuid().ToString("N"), context);
    }

    private sealed class RecordingExploreView : IExploreView
    {
        public ExploreViewState? State { get; private set; }
        public void Render(ExploreViewState state) => State = state;
    }
}
