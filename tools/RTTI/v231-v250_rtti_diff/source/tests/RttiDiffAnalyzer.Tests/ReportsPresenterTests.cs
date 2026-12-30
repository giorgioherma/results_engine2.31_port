using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Reports;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ReportsPresenterTests
{
    [TestMethod]
    public async Task RefreshSortsRecentReportsAndKeepsUnavailableStatesVisible()
    {
        var reports = new[]
        {
            Descriptor("older", ReportIntegrityState.Valid, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)),
            Descriptor("broken", ReportIntegrityState.Corrupt, null) with { Diagnostics = ["hash mismatch"] },
            Descriptor("newer", ReportIntegrityState.Valid, new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero)),
        };
        var view = new RecordingReportsView();
        var presenter = new ReportsPresenter("reports", new FakeReportScanner(reports), new RecordingShell(), view);

        await presenter.RefreshAsync(CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "newer", "older", "broken" }, view.State!.Items.Select(item => item.DisplayName).ToArray());
        Assert.AreEqual(ReportIntegrityState.Corrupt, view.State.Items[2].Integrity);
        StringAssert.Contains(view.State.Items[2].Diagnostic!, "hash mismatch");
        Assert.IsFalse(view.State.Items[2].CanOpenReport);
    }

    [TestMethod]
    public async Task PrepareRemoval_rejects_entry_missing_from_current_catalog()
    {
        using var temporary = new ReportFixture();
        var reportDirectory = Directory.CreateDirectory(Path.Combine(temporary.Root, "not-catalogued")).FullName;
        var view = new RecordingReportsView();
        var presenter = new ReportsPresenter(temporary.Root,
            new FakeReportScanner([]), new RecordingShell(), new ManagedReportRemovalGuard(),
            new RecordingRecycleBin(new(ReportRecycleOutcome.Removed)), view);
        await presenter.RefreshAsync(CancellationToken.None);

        var preparation = presenter.PrepareRemoval(reportDirectory);

        Assert.IsNull(preparation.Candidate);
        Assert.IsFalse(string.IsNullOrWhiteSpace(preparation.ErrorMessage));
    }

    [TestMethod]
    public async Task PrepareRemoval_returns_validated_catalog_candidate()
    {
        using var temporary = new ReportFixture();
        var reportDirectory = Directory.CreateDirectory(Path.Combine(temporary.Root, "report-a")).FullName;
        var report = Descriptor("report-a", ReportIntegrityState.Valid, DateTimeOffset.UtcNow) with { DirectoryPath = reportDirectory };
        var presenter = new ReportsPresenter(temporary.Root,
            new FakeReportScanner([report]), new RecordingShell(), new ManagedReportRemovalGuard(),
            new RecordingRecycleBin(new(ReportRecycleOutcome.Removed)), new RecordingReportsView());
        await presenter.RefreshAsync(CancellationToken.None);

        var preparation = presenter.PrepareRemoval(reportDirectory);

        Assert.IsNotNull(preparation.Candidate);
        Assert.AreEqual(Path.GetFullPath(reportDirectory), preparation.Candidate.DirectoryPath);
        Assert.AreEqual("report-a", preparation.Candidate.DisplayName);
        Assert.IsNull(preparation.ErrorMessage);
    }

    [TestMethod]
    public async Task RemoveAsync_revalidates_after_preparation_and_does_not_call_recycler_when_target_changed_or_disappeared()
    {
        using var temporary = new ReportFixture();
        var reportDirectory = Directory.CreateDirectory(Path.Combine(temporary.Root, "report-a")).FullName;
        var report = Descriptor("report-a", ReportIntegrityState.Valid, DateTimeOffset.UtcNow) with { DirectoryPath = reportDirectory };
        var recycler = new RecordingRecycleBin(new(ReportRecycleOutcome.Removed));
        var view = new RecordingReportsView();
        var presenter = new ReportsPresenter(temporary.Root,
            new FakeReportScanner([report]), new RecordingShell(), new ManagedReportRemovalGuard(), recycler, view);
        await presenter.RefreshAsync(CancellationToken.None);
        var preparation = presenter.PrepareRemoval(reportDirectory);
        Directory.Delete(reportDirectory);

        var result = await presenter.RemoveAsync(preparation.Candidate!, CancellationToken.None);

        Assert.AreEqual(ReportRecycleOutcome.Failed, result.Outcome);
        Assert.AreEqual(0, recycler.Paths.Count);
        Assert.AreEqual(1, view.State!.Items.Count);
    }

    [TestMethod]
    public async Task RemoveAsync_keeps_report_visible_when_recycler_cancels_or_fails()
    {
        foreach (var expected in new[]
                 {
                     new ReportRecycleResult(ReportRecycleOutcome.Cancelled, "Cancelled by user."),
                     new ReportRecycleResult(ReportRecycleOutcome.Failed, "Recycle Bin unavailable."),
                 })
        {
            using var temporary = new ReportFixture();
            var reportDirectory = Directory.CreateDirectory(Path.Combine(temporary.Root, "report-a")).FullName;
            var report = Descriptor("report-a", ReportIntegrityState.Valid, DateTimeOffset.UtcNow) with { DirectoryPath = reportDirectory };
            var view = new RecordingReportsView();
            var presenter = new ReportsPresenter(temporary.Root,
                new FakeReportScanner([report]), new RecordingShell(), new ManagedReportRemovalGuard(),
                new RecordingRecycleBin(expected), view);
            await presenter.RefreshAsync(CancellationToken.None);
            var preparation = presenter.PrepareRemoval(reportDirectory);

            var result = await presenter.RemoveAsync(preparation.Candidate!, CancellationToken.None);

            Assert.AreEqual(expected, result);
            Assert.AreEqual(1, view.State!.Items.Count, expected.Outcome.ToString());
        }
    }

    [TestMethod]
    public async Task RemoveAsync_rescans_and_removes_item_after_success()
    {
        using var temporary = new ReportFixture();
        var reportDirectory = Directory.CreateDirectory(Path.Combine(temporary.Root, "report-a")).FullName;
        var report = Descriptor("report-a", ReportIntegrityState.Valid, DateTimeOffset.UtcNow) with { DirectoryPath = reportDirectory };
        var scanner = new SequentialReportScanner([report], []);
        var recycler = new RecordingRecycleBin(new(ReportRecycleOutcome.Removed));
        var view = new RecordingReportsView();
        var presenter = new ReportsPresenter(temporary.Root, scanner, new RecordingShell(),
            new ManagedReportRemovalGuard(), recycler, view);
        await presenter.RefreshAsync(CancellationToken.None);
        var preparation = presenter.PrepareRemoval(reportDirectory);

        var result = await presenter.RemoveAsync(preparation.Candidate!, CancellationToken.None);

        Assert.AreEqual(ReportRecycleOutcome.Removed, result.Outcome);
        CollectionAssert.AreEqual(new[] { reportDirectory }, recycler.Paths.ToArray());
        Assert.AreEqual(2, scanner.ScanCount);
        Assert.AreEqual(0, view.State!.Items.Count);
    }

    [TestMethod]
    public async Task OpenActionsUseOnlyValidManifestBackedEntries()
    {
        var valid = Descriptor("valid", ReportIntegrityState.Valid, DateTimeOffset.UtcNow) with
        {
            Artifacts = [new OutputArtifact("rtti-diff-report.html", 10, new string('A', 64))],
        };
        var corrupt = Descriptor("corrupt", ReportIntegrityState.Corrupt, null);
        var shell = new RecordingShell();
        var presenter = new ReportsPresenter("reports", new FakeReportScanner([valid, corrupt]), shell, new RecordingReportsView());
        await presenter.RefreshAsync(CancellationToken.None);

        Assert.IsTrue(presenter.OpenFolder(valid.DirectoryPath));
        Assert.IsTrue(presenter.OpenHtml(valid.DirectoryPath));
        Assert.IsFalse(presenter.OpenHtml(corrupt.DirectoryPath));
        Assert.AreEqual(valid.DirectoryPath, shell.Folders.Single());
        Assert.AreEqual(Path.Combine(valid.DirectoryPath, "rtti-diff-report.html"), shell.Files.Single());
    }

    private static ReportDescriptor Descriptor(string name, ReportIntegrityState state, DateTimeOffset? generated) => new(
        Path.GetFullPath(Path.Combine("reports", name)), name, state, [], [],
        new ToolMetadata("RTTI Diff Explorer", "1.0", "1.0"),
        new InputIdentity("old", null, false, DumpSourceKind.Directory, null, "old", "1.0"),
        new InputIdentity("new", null, false, DumpSourceKind.Directory, null, "new", "1.0"), generated);

    private sealed class RecordingReportsView : IReportsView
    {
        public ReportsViewState? State { get; private set; }
        public void Render(ReportsViewState state) => State = state;
    }

    private sealed class FakeReportScanner(IReadOnlyList<ReportDescriptor> reports) : IReportCatalogScanner
    {
        public Task<IReadOnlyList<ReportDescriptor>> ScanAsync(string root, CancellationToken cancellationToken) =>
            Task.FromResult(reports);
    }

    private sealed class SequentialReportScanner(params IReadOnlyList<ReportDescriptor>[] scans) : IReportCatalogScanner
    {
        public int ScanCount { get; private set; }

        public Task<IReadOnlyList<ReportDescriptor>> ScanAsync(string root, CancellationToken cancellationToken)
        {
            var index = Math.Min(ScanCount, scans.Length - 1);
            ScanCount++;
            return Task.FromResult(scans[index]);
        }
    }

    private sealed class RecordingRecycleBin(ReportRecycleResult result) : IReportRecycleBin
    {
        public List<string> Paths { get; } = [];

        public Task<ReportRecycleResult> RecycleAsync(string directoryPath, CancellationToken cancellationToken)
        {
            Paths.Add(directoryPath);
            return Task.FromResult(result);
        }
    }

    private sealed class RecordingShell : IShellLocationLauncher
    {
        public List<string> Folders { get; } = [];
        public List<string> Files { get; } = [];
        public void OpenFolder(string path) => Folders.Add(path);
        public void OpenFile(string path) => Files.Add(path);
    }
}
