using System.IO;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Reports;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class ReportsViewModelTests
{
    [TestMethod]
    public async Task IntegrityStatesStayDistinctAndOnlyValidHtmlOpens()
    {
        var shell = new RecordingShell();
        var reports = new[]
        {
            Descriptor("valid", ReportIntegrityState.Valid, hasHtml: true),
            Descriptor("missing", ReportIntegrityState.Missing, hasHtml: false),
            Descriptor("corrupt", ReportIntegrityState.Corrupt, hasHtml: false),
        };
        var viewModel = new ReportsViewModel("reports", new FakeScanner(reports), shell, (_, _) => Task.CompletedTask);

        await viewModel.RefreshAsync(CancellationToken.None);

        CollectionAssert.AreEquivalent(
            new[] { ReportIntegrityState.Valid, ReportIntegrityState.Missing, ReportIntegrityState.Corrupt },
            viewModel.Items.Select(item => item.Integrity).ToArray());
        viewModel.SelectedReport = viewModel.Items.Single(item => item.Integrity == ReportIntegrityState.Missing);
        Assert.IsFalse(viewModel.OpenHtmlCommand.CanExecute(null));
        viewModel.SelectedReport = viewModel.Items.Single(item => item.Integrity == ReportIntegrityState.Valid);
        await viewModel.OpenHtmlCommand.ExecuteAsync(null);
        Assert.AreEqual(1, shell.Files.Count);
    }

    [TestMethod]
    public async Task RemoveCommand_is_disabled_without_selection()
    {
        using var temporary = new TemporaryDirectory();
        var directory = Directory.CreateDirectory(Path.Combine(temporary.Path, "report-a")).FullName;
        var descriptor = Descriptor("report-a", ReportIntegrityState.Valid, hasHtml: false) with { DirectoryPath = directory };
        var viewModel = CreateRemovalViewModel(temporary.Path, new FakeScanner([descriptor]), new RecordingConfirmation(true), new RecordingRecycleBin(new(ReportRecycleOutcome.Removed)));
        await viewModel.RefreshAsync(CancellationToken.None);

        Assert.IsFalse(viewModel.RemoveCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task RemoveCommand_requires_confirmation_with_display_name_and_canonical_path()
    {
        using var temporary = new TemporaryDirectory();
        var directory = Directory.CreateDirectory(Path.Combine(temporary.Path, "report-a")).FullName;
        var descriptor = Descriptor("Report A", ReportIntegrityState.Valid, hasHtml: false) with { DirectoryPath = directory };
        var confirmation = new RecordingConfirmation(false);
        var viewModel = CreateRemovalViewModel(temporary.Path, new FakeScanner([descriptor]), confirmation, new RecordingRecycleBin(new(ReportRecycleOutcome.Removed)));
        await viewModel.RefreshAsync(CancellationToken.None);
        viewModel.SelectedReport = viewModel.Items.Single();

        await viewModel.RemoveCommand.ExecuteAsync(null);

        Assert.IsNotNull(confirmation.Candidate);
        Assert.AreEqual("Report A", confirmation.Candidate.DisplayName);
        Assert.AreEqual(Path.GetFullPath(directory), confirmation.Candidate.DirectoryPath);
    }

    [TestMethod]
    public async Task RemoveCommand_cancel_does_not_call_recycler_or_hide_report()
    {
        using var temporary = new TemporaryDirectory();
        var directory = Directory.CreateDirectory(Path.Combine(temporary.Path, "report-a")).FullName;
        var descriptor = Descriptor("report-a", ReportIntegrityState.Valid, hasHtml: false) with { DirectoryPath = directory };
        var recycler = new RecordingRecycleBin(new(ReportRecycleOutcome.Removed));
        var viewModel = CreateRemovalViewModel(temporary.Path, new FakeScanner([descriptor]), new RecordingConfirmation(false), recycler);
        await viewModel.RefreshAsync(CancellationToken.None);
        viewModel.SelectedReport = viewModel.Items.Single();
        var removals = 0;
        viewModel.ReportRemoved += (_, _) => removals++;

        await viewModel.RemoveCommand.ExecuteAsync(null);

        Assert.AreEqual(0, recycler.Paths.Count);
        Assert.AreEqual(1, viewModel.Items.Count);
        Assert.AreEqual(0, removals);
    }

    [TestMethod]
    public async Task RemoveCommand_failure_keeps_selection_and_sets_actionable_warning()
    {
        foreach (var result in new[]
                 {
                     new ReportRecycleResult(ReportRecycleOutcome.Cancelled, "Cancelled by Windows."),
                     new ReportRecycleResult(ReportRecycleOutcome.Failed, "Recycle Bin unavailable."),
                 })
        {
            using var temporary = new TemporaryDirectory();
            var directory = Directory.CreateDirectory(Path.Combine(temporary.Path, "report-a")).FullName;
            var descriptor = Descriptor("report-a", ReportIntegrityState.Valid, hasHtml: false) with { DirectoryPath = directory };
            var viewModel = CreateRemovalViewModel(temporary.Path, new FakeScanner([descriptor]), new RecordingConfirmation(true), new RecordingRecycleBin(result));
            await viewModel.RefreshAsync(CancellationToken.None);
            viewModel.SelectedReport = viewModel.Items.Single();
            var removals = 0;
            viewModel.ReportRemoved += (_, _) => removals++;

            await viewModel.RemoveCommand.ExecuteAsync(null);

            Assert.IsNotNull(viewModel.SelectedReport, result.Outcome.ToString());
            StringAssert.Contains(viewModel.Warning!, result.ErrorMessage!, result.Outcome.ToString());
            Assert.AreEqual(0, removals, result.Outcome.ToString());
        }
    }

    [TestMethod]
    public async Task RemoveCommand_success_clears_stale_selection_and_raises_ReportRemoved_once()
    {
        using var temporary = new TemporaryDirectory();
        var directory = Directory.CreateDirectory(Path.Combine(temporary.Path, "report-a")).FullName;
        var descriptor = Descriptor("report-a", ReportIntegrityState.Valid, hasHtml: false) with { DirectoryPath = directory };
        var viewModel = CreateRemovalViewModel(temporary.Path, new SequentialScanner([descriptor], []), new RecordingConfirmation(true), new RecordingRecycleBin(new(ReportRecycleOutcome.Removed)));
        await viewModel.RefreshAsync(CancellationToken.None);
        viewModel.SelectedReport = viewModel.Items.Single();
        var removals = 0;
        viewModel.ReportRemoved += (_, _) => removals++;

        await viewModel.RemoveCommand.ExecuteAsync(null);

        Assert.AreEqual(0, viewModel.Items.Count);
        Assert.IsNull(viewModel.SelectedReport);
        Assert.AreEqual(1, removals);
    }

    [TestMethod]
    public async Task RemoveCommand_race_after_confirmation_sets_warning_and_does_not_call_recycler()
    {
        using var temporary = new TemporaryDirectory();
        var directory = Directory.CreateDirectory(Path.Combine(temporary.Path, "report-a")).FullName;
        var descriptor = Descriptor("report-a", ReportIntegrityState.Valid, hasHtml: false) with { DirectoryPath = directory };
        var recycler = new RecordingRecycleBin(new(ReportRecycleOutcome.Removed));
        var confirmation = new RecordingConfirmation(true, _ => Directory.Delete(directory));
        var viewModel = CreateRemovalViewModel(temporary.Path, new FakeScanner([descriptor]), confirmation, recycler);
        await viewModel.RefreshAsync(CancellationToken.None);
        viewModel.SelectedReport = viewModel.Items.Single();

        await viewModel.RemoveCommand.ExecuteAsync(null);

        Assert.AreEqual(0, recycler.Paths.Count);
        Assert.IsNotNull(viewModel.SelectedReport);
        Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.Warning));
    }

    [TestMethod]
    public async Task ExploreSelected_opens_selected_directory_once()
    {
        var expected = Descriptor("selected", ReportIntegrityState.Valid, hasHtml: true);
        var opened = new List<string>();
        var viewModel = new ReportsViewModel(
            "reports",
            new FakeScanner([expected]),
            new RecordingShell(),
            (path, _) =>
            {
                opened.Add(path);
                return Task.CompletedTask;
            });
        await viewModel.RefreshAsync(CancellationToken.None);
        viewModel.SelectedReport = viewModel.Items.Single();

        await viewModel.ExploreSelectedCommand.ExecuteAsync(null);

        CollectionAssert.AreEqual(new[] { expected.DirectoryPath }, opened);
    }

    [TestMethod]
    public async Task ExploreSelected_is_disabled_for_invalid_or_missing_report()
    {
        var reports = new[]
        {
            Descriptor("missing", ReportIntegrityState.Missing, hasHtml: false),
            Descriptor("corrupt", ReportIntegrityState.Corrupt, hasHtml: false),
        };
        var viewModel = new ReportsViewModel(
            "reports",
            new FakeScanner(reports),
            new RecordingShell(),
            (_, _) => throw new AssertFailedException("Invalid reports must not be sent to Explore."));
        await viewModel.RefreshAsync(CancellationToken.None);

        foreach (var report in viewModel.Items)
        {
            viewModel.SelectedReport = report;
            Assert.IsFalse(viewModel.ExploreSelectedCommand.CanExecute(null), report.Integrity.ToString());
        }
    }

    [TestMethod]
    public async Task DoubleClick_command_does_not_fall_back_to_html()
    {
        var shell = new RecordingShell();
        var report = Descriptor("selected", ReportIntegrityState.Valid, hasHtml: true);
        var viewModel = new ReportsViewModel(
            "reports",
            new FakeScanner([report]),
            shell,
            (_, _) => Task.CompletedTask);
        await viewModel.RefreshAsync(CancellationToken.None);
        viewModel.SelectedReport = viewModel.Items.Single();

        await viewModel.ExploreSelectedCommand.ExecuteAsync(null);

        Assert.AreEqual(0, shell.Files.Count);
    }

    private static ReportDescriptor Descriptor(string name, ReportIntegrityState state, bool hasHtml) => new(
        Path.GetFullPath(Path.Combine("reports", name)),
        name,
        state,
        state == ReportIntegrityState.Corrupt ? ["hash mismatch"] : [],
        hasHtml ? [new OutputArtifact("rtti-diff-report.html", 10, new string('A', 64))] : [],
        new ToolMetadata("RTTI Diff Explorer", "1.0", "1.0"),
        new InputIdentity("old", null, false, DumpSourceKind.Directory, null, "old", "1.0"),
        new InputIdentity("new", null, false, DumpSourceKind.Directory, null, "new", "1.0"),
        DateTimeOffset.UtcNow);

    private static ReportsViewModel CreateRemovalViewModel(
        string reportsRoot,
        IReportCatalogScanner scanner,
        IReportRemovalConfirmationService confirmation,
        IReportRecycleBin recycleBin) => new(
            reportsRoot,
            scanner,
            new RecordingShell(),
            (_, _) => Task.CompletedTask,
            confirmation,
            recycleBin);

    private sealed class FakeScanner(IReadOnlyList<ReportDescriptor> reports) : IReportCatalogScanner
    {
        public Task<IReadOnlyList<ReportDescriptor>> ScanAsync(string reportsRoot, CancellationToken cancellationToken) =>
            Task.FromResult(reports);
    }

    private sealed class SequentialScanner(params IReadOnlyList<ReportDescriptor>[] scans) : IReportCatalogScanner
    {
        private int _scanCount;

        public Task<IReadOnlyList<ReportDescriptor>> ScanAsync(string reportsRoot, CancellationToken cancellationToken)
        {
            var index = Math.Min(_scanCount, scans.Length - 1);
            _scanCount++;
            return Task.FromResult(scans[index]);
        }
    }

    private sealed class RecordingConfirmation(bool answer, Action<ReportRemovalCandidate>? beforeReturn = null)
        : IReportRemovalConfirmationService
    {
        public ReportRemovalCandidate? Candidate { get; private set; }

        public bool ConfirmRemoval(ReportRemovalCandidate candidate)
        {
            Candidate = candidate;
            beforeReturn?.Invoke(candidate);
            return answer;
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

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-reports-wpf-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }
        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
