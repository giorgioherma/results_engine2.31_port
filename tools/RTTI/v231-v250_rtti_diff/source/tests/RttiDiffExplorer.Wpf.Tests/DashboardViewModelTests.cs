using System.IO;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Discovery;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reports;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class DashboardViewModelTests
{
    [TestMethod]
    public async Task EmptyAndPopulatedStatesRemainFactual()
    {
        var shell = new RecordingShellLauncher();
        var empty = new DashboardViewModel("dumps", "reports", new FakeDumpScanner([]),
            new FakeReportScanner([]), shell, _ => { });

        await empty.RefreshAsync(CancellationToken.None);

        Assert.AreEqual(0, empty.DumpCount);
        Assert.IsTrue(empty.ShowNoDumpAction);
        Assert.IsFalse(empty.CanStartComparison);
        StringAssert.Contains(empty.Message, "No RTTI dumps");

        var navigation = new List<ShellPage>();
        var populated = new DashboardViewModel("dumps", "reports",
            new FakeDumpScanner([Candidate("old"), Candidate("new")]),
            new FakeReportScanner([new ReportDescriptor("report", "2.31 to 2.5", ReportIntegrityState.Valid, [], [], GeneratedAtUtc: DateTimeOffset.UtcNow)]),
            shell,
            navigation.Add);

        await populated.RefreshAsync(CancellationToken.None);
        await populated.StartComparisonCommand.ExecuteAsync(null);

        Assert.AreEqual(2, populated.ValidDumpCount);
        Assert.AreEqual(1, populated.ReportCount);
        Assert.AreEqual("2.31 to 2.5", populated.LatestReportName);
        Assert.IsTrue(populated.CanStartComparison);
        CollectionAssert.AreEqual(new[] { ShellPage.Compare }, navigation);
    }

    [TestMethod]
    public async Task LoadingFailureBecomesVisibleAndRetryable()
    {
        var viewModel = new DashboardViewModel("dumps", "reports",
            new ThrowingDumpScanner(), new FakeReportScanner([]), new RecordingShellLauncher(), _ => { });

        await viewModel.RefreshAsync(CancellationToken.None);

        Assert.IsFalse(viewModel.IsLoading);
        StringAssert.Contains(viewModel.ErrorMessage!, "scan failed");
        Assert.IsTrue(viewModel.RefreshCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task ChangedWorkspaceRootIsUsedForRefreshAndOpenFolder()
    {
        var roots = new WorkspaceRootProvider(new ApplicationPaths("data", "default", "reports", "settings", "logs"));
        var scanner = new RecordingDumpScanner();
        var shell = new RecordingShellLauncher();
        var viewModel = new DashboardViewModel(roots, "reports", scanner, new FakeReportScanner([]), shell, _ => { });
        var custom = Path.GetFullPath("custom-dumps");
        roots.Update(GuiSettings.Default with { CustomDumpsRoot = custom });

        await viewModel.RefreshAsync(CancellationToken.None);
        await viewModel.OpenDumpsCommand.ExecuteAsync(null);

        Assert.AreEqual(custom, scanner.LastRoot);
        Assert.AreEqual(custom, shell.OpenedFolder);
    }

    private static DumpCandidate Candidate(string name) =>
        new(name, name, DumpSourceKind.Directory, 0, DumpCandidateState.Valid, null);

    private sealed class FakeDumpScanner(IReadOnlyList<DumpCandidate> candidates) : IDumpLibraryScanner
    {
        public Task<IReadOnlyList<DumpCandidate>> ScanAsync(string dumpsRoot, CancellationToken cancellationToken) =>
            Task.FromResult(candidates);
    }

    private sealed class ThrowingDumpScanner : IDumpLibraryScanner
    {
        public Task<IReadOnlyList<DumpCandidate>> ScanAsync(string dumpsRoot, CancellationToken cancellationToken) =>
            throw new IOException("scan failed");
    }

    private sealed class RecordingDumpScanner : IDumpLibraryScanner
    {
        public string? LastRoot { get; private set; }
        public Task<IReadOnlyList<DumpCandidate>> ScanAsync(string dumpsRoot, CancellationToken cancellationToken)
        {
            LastRoot = dumpsRoot;
            return Task.FromResult<IReadOnlyList<DumpCandidate>>([]);
        }
    }

    private sealed class FakeReportScanner(IReadOnlyList<ReportDescriptor> reports) : IReportCatalogScanner
    {
        public Task<IReadOnlyList<ReportDescriptor>> ScanAsync(string reportsRoot, CancellationToken cancellationToken) =>
            Task.FromResult(reports);
    }

    private sealed class RecordingShellLauncher : IShellLocationLauncher
    {
        public string? OpenedFolder { get; private set; }
        public void OpenFolder(string path) => OpenedFolder = path;
        public void OpenFile(string path) { }
    }
}
