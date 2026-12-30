using System.IO;
using RttiDiffAnalyzer.Cli;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Discovery;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class CompareViewModelTests
{
    [TestMethod]
    public async Task BrowseClearSwapAndDuplicatePreventionUseOnePickerPerClick()
    {
        using var paths = new TemporaryApplicationPaths();
        var dialogs = new QueueDialogs("old", "new");
        using var viewModel = Create(paths.Paths, dialogs, new HashValidationService());

        await viewModel.BrowseOldCommand.ExecuteAsync(null);
        await viewModel.BrowseNewCommand.ExecuteAsync(null);

        Assert.AreEqual(2, dialogs.SourceCalls);
        Assert.AreEqual(Path.GetFullPath("old"), viewModel.OldSource.Path);
        Assert.AreEqual(Path.GetFullPath("new"), viewModel.NewSource.Path);
        Assert.IsTrue(viewModel.CanCompare);
        Assert.IsNotNull(viewModel.OutputPath);

        await viewModel.SwapCommand.ExecuteAsync(null);
        Assert.AreEqual(Path.GetFullPath("new"), viewModel.OldSource.Path);

        await viewModel.ClearNewCommand.ExecuteAsync(null);
        Assert.AreEqual(SourceValidationStatus.NotChecked, viewModel.NewSource.Status);
        Assert.IsFalse(viewModel.CanCompare);

        var duplicateDialogs = new QueueDialogs("same", "same");
        using var duplicate = Create(paths.Paths, duplicateDialogs, new HashValidationService());
        await duplicate.BrowseOldCommand.ExecuteAsync(null);
        await duplicate.BrowseNewCommand.ExecuteAsync(null);
        Assert.IsFalse(duplicate.CanCompare);
    }

    [TestMethod]
    public async Task PickerCancellationDoesNotOpenAnotherPicker()
    {
        using var paths = new TemporaryApplicationPaths();
        var dialogs = new QueueDialogs((string?)null);
        using var viewModel = Create(paths.Paths, dialogs, new HashValidationService());

        await viewModel.BrowseOldCommand.ExecuteAsync(null);

        Assert.AreEqual(1, dialogs.SourceCalls);
        Assert.AreEqual(SourceValidationStatus.NotChecked, viewModel.OldSource.Status);
    }

    [TestMethod]
    public async Task BrowseAlwaysStartsAtCurrentManagedRoot()
    {
        using var paths = new TemporaryApplicationPaths();
        var roots = new WorkspaceRootProvider(paths.Paths);
        var custom = Path.Combine(paths.Root, "custom");
        roots.Update(GuiSettings.Default with { CustomDumpsRoot = custom });
        var dialogs = new QueueDialogs((string?)null);
        using var viewModel = new CompareViewModel(
            paths.Paths, roots, new EmptyDumpScanner(), new HashValidationService(), dialogs,
            new NoOpShellLauncher(),
            new GuiComparisonController(new RecordingRunner(true), new NoOpHtmlLauncher()));

        await viewModel.BrowseOldCommand.ExecuteAsync(null);

        Assert.AreEqual(Path.GetFullPath(custom), dialogs.InitialRoot);
    }

    [TestMethod]
    public async Task ComparePublishesSuccessAndFailureWithoutLosingSources()
    {
        using var paths = new TemporaryApplicationPaths();
        var dialogs = new QueueDialogs("old", "new");
        var runner = new RecordingRunner(success: true);
        using var viewModel = Create(paths.Paths, dialogs, new HashValidationService(), runner);
        await viewModel.BrowseOldCommand.ExecuteAsync(null);
        await viewModel.BrowseNewCommand.ExecuteAsync(null);

        await viewModel.CompareCommand.ExecuteAsync(null);

        Assert.IsNotNull(viewModel.Result);
        Assert.AreEqual("Comparison complete", viewModel.StatusText);
        Assert.AreEqual(1, runner.Calls);
        Assert.AreEqual(Path.GetFullPath("old"), viewModel.OldSource.Path);

        var failingDialogs = new QueueDialogs("old", "new");
        using var failing = Create(paths.Paths, failingDialogs, new HashValidationService(), new RecordingRunner(success: false));
        await failing.BrowseOldCommand.ExecuteAsync(null);
        await failing.BrowseNewCommand.ExecuteAsync(null);
        await failing.CompareCommand.ExecuteAsync(null);
        StringAssert.Contains(failing.Warning!, "comparison failed");
        Assert.AreEqual("Comparison failed", failing.StatusText);
    }

    [TestMethod]
    public async Task SuccessfulComparisonRaisesOneCompletionNotificationForReportRefresh()
    {
        using var paths = new TemporaryApplicationPaths();
        var dialogs = new QueueDialogs("old", "new");
        using var viewModel = Create(paths.Paths, dialogs, new HashValidationService());
        var completions = 0;
        viewModel.ComparisonCompleted += (_, _) => completions++;
        await viewModel.BrowseOldCommand.ExecuteAsync(null);
        await viewModel.BrowseNewCommand.ExecuteAsync(null);

        await viewModel.CompareCommand.ExecuteAsync(null);

        Assert.AreEqual(1, completions);
        Assert.IsNotNull(viewModel.Result);
    }

    private static CompareViewModel Create(
        ApplicationPaths paths,
        IGuiDialogService dialogs,
        ISourceValidationService validation,
        ICliComparisonRunner? runner = null) =>
        new(
            paths,
            new EmptyDumpScanner(),
            validation,
            dialogs,
            new NoOpShellLauncher(),
            new GuiComparisonController(runner ?? new RecordingRunner(success: true), new NoOpHtmlLauncher()),
            () => new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero));

    private sealed class EmptyDumpScanner : IDumpLibraryScanner
    {
        public Task<IReadOnlyList<DumpCandidate>> ScanAsync(string dumpsRoot, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DumpCandidate>>([]);
    }

    private sealed class HashValidationService : ISourceValidationService
    {
        public Task<SourceValidationResult> ValidateAsync(string path, string? declaredLabel, CancellationToken cancellationToken)
        {
            var fullPath = Path.GetFullPath(path);
            var hash = Path.GetFileName(fullPath).Equals("same", StringComparison.OrdinalIgnoreCase) ? "same" : fullPath;
            var identity = new InputIdentity(fullPath, declaredLabel, false, DumpSourceKind.Directory, null, hash, "red4-rttidumper-json-v1");
            return Task.FromResult(SourceValidationResult.Valid(identity, new(2, 1, 1, 1)));
        }
    }

    private sealed class QueueDialogs(params string?[] sources) : IGuiDialogService
    {
        private readonly Queue<string?> _sources = new(sources);
        public int SourceCalls { get; private set; }
        public string? InitialRoot { get; private set; }
        public string? BrowseSource()
        {
            SourceCalls++;
            return _sources.Count == 0 ? null : _sources.Dequeue();
        }
        public string? BrowseOutputDirectory() => null;
        public string? BrowseSource(string initialDirectory)
        {
            InitialRoot = initialDirectory;
            return BrowseSource();
        }
    }

    private sealed class RecordingRunner(bool success) : ICliComparisonRunner
    {
        public int Calls { get; private set; }
        public Task<CliRunResult> RunAsync(CliOptions options, CancellationToken cancellationToken)
        {
            Calls++;
            if (!success) throw new InvalidOperationException("comparison failed");
            var change = new ClassifiedChange("id", "class:A", RttiEntityKind.Class, ChangeKind.Modified,
                ChangeSeverity.Compatible, ChangeConfidence.High, "RULE", "reason", [], []);
            return Task.FromResult(new CliRunResult(
                DiffSummary.Create([change]),
                options.OutputDirectory!,
                Path.Combine(options.OutputDirectory!, "rtti-diff-report.html")));
        }
    }

    private sealed class NoOpShellLauncher : IShellLocationLauncher
    {
        public void OpenFolder(string path) { }
        public void OpenFile(string path) { }
    }

    private sealed class NoOpHtmlLauncher : IHtmlReportLauncher
    {
        public void Open(string path) { }
    }

    private sealed class TemporaryApplicationPaths : IDisposable
    {
        public TemporaryApplicationPaths()
        {
            Root = Path.Combine(Path.GetTempPath(), $"rtti-wpf-compare-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Root);
            Paths = new(
                Root,
                Path.Combine(Root, "Dumps"),
                Path.Combine(Root, "Reports"),
                Path.Combine(Root, "settings.json"),
                Path.Combine(Root, "Logs"));
            Paths.EnsureManagedFolders();
        }

        public string Root { get; }
        public ApplicationPaths Paths { get; }
        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}
