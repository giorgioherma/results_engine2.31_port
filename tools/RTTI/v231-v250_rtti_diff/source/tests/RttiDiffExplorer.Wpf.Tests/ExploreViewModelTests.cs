using System.Security.Cryptography;
using System.IO;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.SourceEvidence;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class ExploreViewModelTests
{
    [TestMethod]
    public async Task OpenAsync_returns_true_for_valid_report_without_source_evidence()
    {
        using var report = await ExploreReportFixture.CreateAsync([
            Change("selected", "class:Player/property:health", ChangeConfidence.High),
        ]);
        var viewModel = NewViewModel();

        var opened = await viewModel.OpenAsync(report.Directory, CancellationToken.None);

        Assert.IsTrue(opened);
        Assert.AreEqual(1, viewModel.Items.Count);
        Assert.IsNull(viewModel.Warning);
    }

    [TestMethod]
    public async Task OpenAsync_returns_false_for_invalid_canonical_report()
    {
        using var directory = new TemporaryExploreDirectory();
        var viewModel = NewViewModel();

        var opened = await viewModel.OpenAsync(directory.Path, CancellationToken.None);

        Assert.IsFalse(opened);
        StringAssert.Contains(viewModel.Warning, "Unable to open report");
    }

    [TestMethod]
    public async Task Missing_preview_keeps_change_list_and_reports_precise_unavailable_state()
    {
        using var report = await ExploreReportFixture.CreateAsync([
            Change("selected", "class:Player/property:health", ChangeConfidence.High),
        ]);
        var viewModel = NewViewModel();
        Assert.IsTrue(await viewModel.OpenAsync(report.Directory, CancellationToken.None));
        viewModel.SelectedItem = viewModel.Items.Single();

        await viewModel.OpenNewCommand.ExecuteAsync(null);

        Assert.AreEqual(1, viewModel.Items.Count);
        Assert.AreEqual("selected", viewModel.SelectedItem!.Id);
        Assert.AreEqual(SourceLocationState.SourceUnavailable, viewModel.Inspector.NewPreview.State);
        Assert.IsNull(viewModel.Inspector.NewPreview.Content);
        StringAssert.Contains(viewModel.Inspector.NewPreview.Message, "unavailable");
    }

    [TestMethod]
    public async Task SearchToggleFiltersPaginationAndSelectionRemainConsistent()
    {
        using var report = await ExploreReportFixture.CreateAsync(
            Enumerable.Range(0, 102).Select(index => Change(
                $"change-{index:D3}",
                index == 101 ? "class:Vehicle/property:speed" : $"class:Player{index:D3}/property:health",
                index == 101 ? ChangeConfidence.Low : ChangeConfidence.High)).ToArray());
        var viewModel = NewViewModel();
        await viewModel.OpenAsync(report.Directory, CancellationToken.None);

        Assert.AreEqual(102, viewModel.TotalCount);
        Assert.AreEqual(100, viewModel.Items.Count);
        await viewModel.NextPageCommand.ExecuteAsync(null);
        Assert.AreEqual(1, viewModel.PageIndex);
        viewModel.SelectedItem = viewModel.Items.Single(item => item.Id == "change-101");
        viewModel.SearchText = "speed";
        viewModel.ToggleConfidence(ChangeConfidence.Low);
        viewModel.ToggleDomain("Vehicles");

        Assert.AreEqual("change-101", viewModel.SelectedItem!.Id);
        Assert.AreEqual(1, viewModel.TotalCount);
        CollectionAssert.Contains(viewModel.SelectedItem.Domains.ToArray(), "Vehicles");

        viewModel.ToggleConfidence(ChangeConfidence.Low);
        viewModel.ToggleDomain("Vehicles");
        viewModel.SearchText = "";
        await viewModel.PreviousSelectionCommand.ExecuteAsync(null);
        Assert.AreEqual("change-100", viewModel.SelectedItem!.Id);
        await viewModel.NextSelectionCommand.ExecuteAsync(null);
        Assert.AreEqual("change-101", viewModel.SelectedItem!.Id);
    }

    [TestMethod]
    public async Task InspectorCopiesStableFieldsAndExportsOnlyTheSelectedContext()
    {
        using var report = await ExploreReportFixture.CreateAsync([
            Change("first", "class:Player/property:health", ChangeConfidence.High),
            Change("second", "class:Vehicle/property:speed", ChangeConfidence.High) with
            {
                RuleCode = "PROPERTY_TYPE_CHANGED",
                Deltas = [new("type", "Int32", "Float")],
            },
        ]);
        var interaction = new RecordingExploreInteraction();
        var viewModel = NewViewModel(interaction: interaction);
        await viewModel.OpenAsync(report.Directory, CancellationToken.None);
        viewModel.SelectedItem = viewModel.Items.Single(item => item.Id == "second");

        await viewModel.CopyIdCommand.ExecuteAsync(null);
        await viewModel.CopyEntityPathCommand.ExecuteAsync(null);
        await viewModel.CopyRuleCommand.ExecuteAsync(null);
        await viewModel.ExportContextCommand.ExecuteAsync(null);

        CollectionAssert.AreEqual(new[] { "second", "class:Vehicle/property:speed", "PROPERTY_TYPE_CHANGED" }, interaction.Copied.ToArray());
        StringAssert.Contains(interaction.ExportedText, "\"id\": \"second\"");
        Assert.IsFalse(interaction.ExportedText.Contains("\"id\": \"first\"", StringComparison.Ordinal));
        Assert.AreEqual("Int32", viewModel.Inspector.Deltas.Single().Before);
        Assert.AreEqual("Float", viewModel.Inspector.Deltas.Single().After);
    }

    [TestMethod]
    public async Task OldNewAndCompareCommandsShowBoundedExactOrUnavailableEvidence()
    {
        using var report = await ExploreReportFixture.CreateAsync([
            Change("selected", "class:Player/property:health", ChangeConfidence.High),
        ]);
        var preview = new RecordingPreviewService();
        var viewModel = NewViewModel(preview: preview);
        await viewModel.OpenAsync(report.Directory, CancellationToken.None);
        viewModel.SelectedItem = viewModel.Items.Single();

        Assert.AreEqual(0, preview.Requests.Count, "Selecting a row must not load source documents eagerly.");
        await viewModel.OpenOldCommand.ExecuteAsync(null);
        Assert.AreEqual(InspectorTab.Old, viewModel.Inspector.ActiveTab);
        Assert.AreEqual("{ \"health\": 100 }", viewModel.Inspector.OldPreview.Content);
        Assert.IsTrue(viewModel.Inspector.OldPreview.IsExact);

        await viewModel.OpenNewCommand.ExecuteAsync(null);
        Assert.AreEqual(InspectorTab.New, viewModel.Inspector.ActiveTab);
        Assert.IsFalse(viewModel.Inspector.NewPreview.IsExact);
        StringAssert.Contains(viewModel.Inspector.NewPreview.Message, "unavailable");

        await viewModel.CompareSourcesCommand.ExecuteAsync(null);
        Assert.AreEqual(InspectorTab.Compare, viewModel.Inspector.ActiveTab);
        CollectionAssert.AreEqual(
            new[] { SourceEvidenceSide.Old, SourceEvidenceSide.New },
            preview.Requests.ToArray());
    }

    [TestMethod]
    public async Task InspectorTabsLoadEvidenceOnceAndContextPreviewsSelectionBeforeExport()
    {
        using var report = await ExploreReportFixture.CreateAsync([
            Change("selected", "class:Player/property:health", ChangeConfidence.High) with
            {
                Deltas = [new("type", "Int32", "Float"), new("flags", "1", "2")],
            },
        ]);
        var preview = new RecordingPreviewService();
        var viewModel = NewViewModel(preview: preview);
        await viewModel.OpenAsync(report.Directory, CancellationToken.None);
        viewModel.SelectedItem = viewModel.Items.Single();

        await viewModel.ActivateInspectorTabAsync(InspectorTab.Old, CancellationToken.None);
        await viewModel.ActivateInspectorTabAsync(InspectorTab.Old, CancellationToken.None);
        await viewModel.ActivateInspectorTabAsync(InspectorTab.Compare, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { SourceEvidenceSide.Old, SourceEvidenceSide.New }, preview.Requests.ToArray());
        Assert.AreEqual(InspectorTab.Compare, viewModel.Inspector.ActiveTab);
        Assert.AreEqual(1, viewModel.Inspector.ContextPreview.ChangeCount);
        Assert.AreEqual(2, viewModel.Inspector.ContextPreview.DeltaCount);
        StringAssert.Contains(viewModel.Inspector.ContextPreview.Message, "bounded");
    }

    [TestMethod]
    public async Task ChangingSelectionCancelsStaleEvidenceAndDoesNotPublishIt()
    {
        using var report = await ExploreReportFixture.CreateAsync([
            Change("first", "class:Player/property:health", ChangeConfidence.High),
            Change("second", "class:Vehicle/property:speed", ChangeConfidence.High),
        ]);
        var preview = new ControlledPreviewService();
        var viewModel = NewViewModel(preview: preview);
        await viewModel.OpenAsync(report.Directory, CancellationToken.None);
        viewModel.SelectedItem = viewModel.Items.Single(item => item.Id == "first");

        var staleLoad = viewModel.ActivateInspectorTabAsync(InspectorTab.Old, CancellationToken.None);
        await preview.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
        viewModel.SelectedItem = viewModel.Items.Single(item => item.Id == "second");
        await staleLoad;

        Assert.IsTrue(preview.WasCancelled);
        Assert.AreEqual("second", viewModel.Inspector.Id);
        Assert.IsNull(viewModel.Inspector.OldPreview.Content);
        Assert.AreEqual(InspectorTab.Summary, viewModel.Inspector.ActiveTab);
    }

    [TestMethod]
    public async Task PresentFacetFamiliesToggleAndGroupedModeRemainBounded()
    {
        using var report = await ExploreReportFixture.CreateAsync([
            Change("player", "class:Player/property:health", ChangeConfidence.High),
            Change("vehicle", "class:Vehicle/property:speed", ChangeConfidence.Low),
        ]);
        var viewModel = NewViewModel();
        await viewModel.OpenAsync(report.Directory, CancellationToken.None);

        Assert.AreEqual(1, viewModel.SeverityFilters.Count);
        Assert.AreEqual(1, viewModel.EntityKindFilters.Count);
        Assert.AreEqual(1, viewModel.ChangeKindFilters.Count);
        Assert.AreEqual(2, viewModel.ConfidenceFilters.Count);
        Assert.AreEqual(2, viewModel.DomainFilters.Count);
        Assert.IsTrue(viewModel.SeverityFilters.All(item => item.Count > 0));
        Assert.IsTrue(viewModel.DomainFilters.All(item => item.Count > 0));
        Assert.AreEqual(2, viewModel.Summary.Total);

        var vehicle = viewModel.DomainFilters.Single(item => item.Label == "Vehicles");
        await viewModel.ToggleFilterCommand.ExecuteAsync(vehicle);
        Assert.IsTrue(viewModel.DomainFilters.Single(item => item.Label == "Vehicles").IsSelected);
        Assert.AreEqual(1, viewModel.TotalCount);
        await viewModel.ToggleFilterCommand.ExecuteAsync(viewModel.DomainFilters.Single(item => item.Label == "Vehicles"));
        Assert.AreEqual(2, viewModel.TotalCount);

        viewModel.ViewMode = ExploreViewMode.Grouped;
        Assert.AreEqual(2, viewModel.OwnerTotalCount);
        Assert.AreEqual(2, viewModel.Owners.Count);
    }

    private static ExploreViewModel NewViewModel(
        RecordingExploreInteraction? interaction = null,
        IChangePreviewService? preview = null) =>
        new(interaction ?? new RecordingExploreInteraction(), preview ?? new RecordingPreviewService());

    private static ClassifiedChange Change(string id, string path, ChangeConfidence confidence) => new(
        id, path, RttiEntityKind.Property, ChangeKind.Modified, ChangeSeverity.Breaking,
        confidence, "RULE", "Factual explanation.", [new("type", "Before", "After")], []);

    private sealed class RecordingExploreInteraction : IExploreInteractionService
    {
        private readonly MemoryStream _export = new();
        public List<string> Copied { get; } = [];
        public string ExportedText => System.Text.Encoding.UTF8.GetString(_export.ToArray());
        public string? ChooseReportDirectory() => null;
        public Task<Stream?> CreateContextExportAsync(CancellationToken cancellationToken) => Task.FromResult<Stream?>(_export);
        public void CopyText(string text) => Copied.Add(text);
    }

    private sealed class RecordingPreviewService : IChangePreviewService
    {
        public List<SourceEvidenceSide> Requests { get; } = [];

        public Task<SourcePreviewState> LoadAsync(
            ExploreSelection selection,
            SourceEvidenceSide side,
            CancellationToken cancellationToken)
        {
            Requests.Add(side);
            return Task.FromResult(side == SourceEvidenceSide.Old
                ? new SourcePreviewState(side, SourceLocationState.Exact, "classes.json", "{ \"health\": 100 }", "Exact verified source.", false)
                : new SourcePreviewState(side, SourceLocationState.SourceUnavailable, null, null, "Exact source unavailable.", false));
        }
    }

    private sealed class ControlledPreviewService : IChangePreviewService
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool WasCancelled { get; private set; }

        public async Task<SourcePreviewState> LoadAsync(
            ExploreSelection selection,
            SourceEvidenceSide side,
            CancellationToken cancellationToken)
        {
            Started.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                throw new InvalidOperationException("The controlled preview should only complete through cancellation.");
            }
            catch (OperationCanceledException)
            {
                WasCancelled = true;
                throw;
            }
        }
    }

    private sealed class TemporaryExploreDirectory : IDisposable
    {
        public TemporaryExploreDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-invalid-report-{Guid.NewGuid():N}");
            System.IO.Directory.CreateDirectory(Path);
        }

        public string Path { get; }
        public void Dispose() => System.IO.Directory.Delete(Path, recursive: true);
    }
}

internal sealed class ExploreReportFixture : IDisposable
{
    private ExploreReportFixture(string root, string directory)
    {
        Root = root;
        Directory = directory;
    }

    public string Root { get; }
    public string Directory { get; }

    public static async Task<ExploreReportFixture> CreateAsync(ClassifiedChange[] changes)
    {
        var root = Path.Combine(Path.GetTempPath(), $"rtti-wpf-explore-{Guid.NewGuid():N}");
        var directory = Path.Combine(root, "report");
        System.IO.Directory.CreateDirectory(directory);
        var context = new ReportContext(
            new InputIdentity("old", null, false, DumpSourceKind.Directory, null, new string('a', 64), "1.0"),
            new InputIdentity("new", null, false, DumpSourceKind.Directory, null, new string('b', 64), "1.0"),
            DiffSummary.Create(changes),
            changes,
            new ToolMetadata("RTTI Diff Explorer", "1.0", "1.0"),
            new RunMetrics(DateTimeOffset.UtcNow, 10),
            new HashSet<ReportFormat> { ReportFormat.Json });
        await using var output = new MemoryStream();
        await new JsonReportWriter().WriteAsync(output, context, CancellationToken.None);
        var bytes = output.ToArray();
        await File.WriteAllBytesAsync(Path.Combine(directory, "rtti-diff-report.json"), bytes);
        var artifact = new OutputArtifact("rtti-diff-report.json", bytes.LongLength,
            Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        await using var manifest = File.Create(Path.Combine(directory, "rtti-diff-manifest.json"));
        await new ManifestWriter().WriteAsync(manifest, context, [artifact], CancellationToken.None);
        return new(root, directory);
    }

    public void Dispose() => System.IO.Directory.Delete(Root, recursive: true);
}
