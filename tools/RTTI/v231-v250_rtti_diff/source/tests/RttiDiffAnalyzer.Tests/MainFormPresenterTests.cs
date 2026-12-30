using RttiDiffAnalyzer.Cli;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Discovery;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class MainFormPresenterTests
{
    [TestMethod]
    public async Task FirstLaunchShowsActionableEmptyState()
    {
        var fixture = Fixture();

        await fixture.Presenter.InitializeAsync(CancellationToken.None);

        Assert.IsTrue(fixture.View.State!.ShowEmptyState);
        StringAssert.Contains(fixture.View.State.EmptyStateMessage!, "No RTTI dumps detected");
        Assert.AreEqual(0, fixture.View.State.Candidates.Count);
    }

    [TestMethod]
    public async Task RefreshShowsValidAndInvalidCandidatesWithDiagnostics()
    {
        var fixture = Fixture(candidates:
        [
            Candidate("valid.zip", DumpCandidateState.Valid, null),
            Candidate("broken.zip", DumpCandidateState.Invalid, "missing globals"),
        ]);

        await fixture.Presenter.RefreshAsync(CancellationToken.None);

        Assert.IsFalse(fixture.View.State!.ShowEmptyState);
        Assert.AreEqual(2, fixture.View.State.Candidates.Count);
        Assert.AreEqual("missing globals", fixture.View.State.Candidates.Single(x => x.State == DumpCandidateState.Invalid).Diagnostic);
    }

    [TestMethod]
    public async Task FolderActionUsesExactManagedPathAndShellFailureBecomesWarning()
    {
        var fixture = Fixture();
        fixture.Shell.Exception = new InvalidOperationException("Explorer unavailable");

        fixture.Presenter.OpenDumpsFolder();

        Assert.AreEqual(fixture.Paths.Dumps, fixture.Shell.LastFolder);
        StringAssert.Contains(fixture.View.State!.Warning!, "Explorer unavailable");
        await Task.CompletedTask;
    }

    [TestMethod]
    public async Task BrowseSelectsSourceAndRefreshesManagedCandidates()
    {
        var fixture = Fixture();
        fixture.Dialogs.SourcePath = Path.GetFullPath("external-old");

        await fixture.Presenter.BrowseSourceAsync(SourceSlot.Old, CancellationToken.None);

        Assert.AreEqual(Path.GetFullPath("external-old"), fixture.View.State!.OldSource.Path);
        Assert.AreEqual(SourceValidationStatus.Valid, fixture.View.State.OldSource.Status);
        Assert.AreEqual(1, fixture.Scanner.CallCount);
    }

    [TestMethod]
    public async Task SourcePresentationMarksUserLabelsUnverifiedAndInvalidSourcesPrecisely()
    {
        var fixture = Fixture(validation: new PathValidationService());

        await fixture.Presenter.SelectSourceAsync(SourceSlot.Old, "valid", "Vanilla 2.31", CancellationToken.None);
        await fixture.Presenter.SelectSourceAsync(SourceSlot.New, "invalid", null, CancellationToken.None);

        StringAssert.Contains(fixture.View.State!.OldSource.LabelNotice!, "unverified");
        Assert.AreEqual(SourceValidationStatus.Invalid, fixture.View.State.NewSource.Status);
        StringAssert.Contains(fixture.View.State.NewSource.Diagnostic!, "schema");
    }

    [TestMethod]
    public async Task EditingDeclaredLabelRevalidatesSelectedSourceAndMarksItUnverified()
    {
        var fixture = Fixture();
        await fixture.Presenter.SelectSourceAsync(SourceSlot.Old, "valid", null, CancellationToken.None);

        await fixture.Presenter.SetDeclaredLabelAsync(SourceSlot.Old, "  Modded profile  ", CancellationToken.None);

        Assert.AreEqual("Modded profile", fixture.View.State!.OldSource.DeclaredLabel);
        StringAssert.Contains(fixture.View.State.OldSource.LabelNotice!, "unverified");
    }

    [TestMethod]
    public async Task CompareRequiresTwoValidDistinctSourcesAndSafeOutput()
    {
        using var temp = new PresenterTemporaryDirectory();
        var oldPath = temp.Create("old");
        var samePath = temp.Create("same");
        var newPath = temp.Create("new");
        var fixture = Fixture(validation: new PathValidationService());
        await fixture.Presenter.SelectSourceAsync(SourceSlot.Old, oldPath, null, CancellationToken.None);
        Assert.IsFalse(fixture.View.State!.CanCompare);
        await fixture.Presenter.SelectSourceAsync(SourceSlot.New, samePath, null, CancellationToken.None);
        Assert.IsFalse(fixture.View.State.CanCompare);
        await fixture.Presenter.SelectSourceAsync(SourceSlot.New, newPath, null, CancellationToken.None);
        Assert.IsTrue(fixture.View.State.CanCompare);

        fixture.Presenter.SetOutputPath(Path.Combine(oldPath, "reports"));

        Assert.IsFalse(fixture.View.State.CanCompare);
    }

    [TestMethod]
    public async Task SwapClearAndOutputSuggestionPreserveExpectedState()
    {
        var fixture = Fixture(validation: new PathValidationService());
        await fixture.Presenter.SelectSourceAsync(SourceSlot.Old, "old", "2.31", CancellationToken.None);
        await fixture.Presenter.SelectSourceAsync(SourceSlot.New, "new", "2.5", CancellationToken.None);

        Assert.AreEqual("2.31-to-2.5-20261027-143542", Path.GetFileName(fixture.View.State!.OutputPath));
        fixture.Presenter.SwapSources();
        Assert.AreEqual("2.5", fixture.View.State.OldSource.DeclaredLabel);
        fixture.Presenter.ClearSource(SourceSlot.New);
        Assert.AreEqual(SourceValidationStatus.NotChecked, fixture.View.State.NewSource.Status);
        Assert.IsFalse(fixture.View.State.CanCompare);
    }

    [TestMethod]
    public void KeyboardActionsExposeAccessKeys()
    {
        Assert.IsTrue(GuiActionLabels.OpenDumpsFolder.Contains('&'));
        Assert.IsTrue(GuiActionLabels.Refresh.Contains('&'));
        Assert.IsTrue(GuiActionLabels.Browse.Contains('&'));
        Assert.IsTrue(GuiActionLabels.Compare.Contains('&'));
        Assert.IsTrue(GuiActionLabels.Cancel.Contains('&'));
    }

    [TestMethod]
    public void ComparisonStateSupportsCancellationAndSuccessActions()
    {
        var fixture = Fixture();
        using var cancellation = new CancellationTokenSource();

        fixture.Presenter.BeginComparison(cancellation);
        Assert.IsTrue(fixture.View.State!.IsComparing);
        Assert.IsTrue(fixture.View.State.CanCancel);
        fixture.Presenter.CancelComparison();
        Assert.IsTrue(cancellation.IsCancellationRequested);
        StringAssert.Contains(fixture.View.State.StatusText, "Cancelling");
        fixture.Presenter.CompleteComparison(new(12, 2, 3, 4, 3, "reports", "reports/report.html"));

        Assert.IsFalse(fixture.View.State.IsComparing);
        Assert.AreEqual(12, fixture.View.State.Result!.Total);
        Assert.IsTrue(fixture.View.State.Result.CanOpenHtml);
        Assert.IsTrue(fixture.View.State.Result.CanOpenFolder);
    }

    [TestMethod]
    public async Task CompactRenderPreservesSelectedSourcesAndSwitchesAt980LogicalPixels()
    {
        var fixture = Fixture();
        await fixture.Presenter.SelectSourceAsync(SourceSlot.Old, "old", "2.31", CancellationToken.None);
        await fixture.Presenter.SelectSourceAsync(SourceSlot.New, "new", "2.5", CancellationToken.None);
        var oldPath = fixture.View.State!.OldSource.Path;
        var newPath = fixture.View.State.NewSource.Path;

        fixture.Presenter.SetViewportWidth(979);

        Assert.IsTrue(fixture.View.State!.CompactLayout);
        Assert.AreEqual(oldPath, fixture.View.State.OldSource.Path);
        Assert.AreEqual(newPath, fixture.View.State.NewSource.Path);
        Assert.AreEqual("2.31", fixture.View.State.OldSource.DeclaredLabel);
        Assert.AreEqual("2.5", fixture.View.State.NewSource.DeclaredLabel);
        fixture.Presenter.SetViewportWidth(980);
        Assert.IsFalse(fixture.View.State.CompactLayout);
    }

    private static PresenterFixture Fixture(
        IReadOnlyList<DumpCandidate>? candidates = null,
        ISourceValidationService? validation = null)
    {
        var root = Path.GetFullPath(Path.Combine("profile", "Documents", "DShadow", "RTTI Diff Analyzer"));
        var paths = new ApplicationPaths(root, Path.Combine(root, "Dumps"), Path.Combine(root, "Reports"),
            Path.GetFullPath("settings.json"), Path.GetFullPath("Logs"));
        var scanner = new FakeScanner(candidates ?? []);
        var dialogs = new FakeDialogs();
        var shell = new FakeShell();
        var view = new FakeView();
        validation ??= new AlwaysValidService();
        var oldController = new SourceSelectionController(validation);
        var newController = new SourceSelectionController(validation);
        var presenter = new MainFormPresenter(paths, scanner, oldController, newController, dialogs, shell, view,
            () => new DateTimeOffset(2026, 10, 27, 14, 35, 42, TimeSpan.Zero));
        return new(presenter, paths, scanner, dialogs, shell, view, oldController, newController);
    }

    private static DumpCandidate Candidate(string fileName, DumpCandidateState state, string? diagnostic) =>
        new(Path.GetFullPath(fileName), fileName, DumpSourceKind.Zip, 0, state, diagnostic);

    private sealed record PresenterFixture(
        MainFormPresenter Presenter,
        ApplicationPaths Paths,
        FakeScanner Scanner,
        FakeDialogs Dialogs,
        FakeShell Shell,
        FakeView View,
        SourceSelectionController Old,
        SourceSelectionController New) : IDisposable
    {
        public void Dispose()
        {
            Presenter.Dispose();
            Old.Dispose();
            New.Dispose();
        }
    }

    private sealed class FakeView : IMainFormView
    {
        public MainFormViewState? State { get; private set; }
        public void Render(MainFormViewState state) => State = state;
    }

    private sealed class FakeScanner(IReadOnlyList<DumpCandidate> candidates) : IDumpLibraryScanner
    {
        public int CallCount { get; private set; }
        public Task<IReadOnlyList<DumpCandidate>> ScanAsync(string dumpsRoot, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(candidates);
        }
    }

    private sealed class FakeDialogs : IGuiDialogService
    {
        public string? SourcePath { get; set; }
        public string? OutputPath { get; set; }
        public string? BrowseSource() => SourcePath;
        public string? BrowseOutputDirectory() => OutputPath;
    }

    private sealed class FakeShell : IShellLocationLauncher
    {
        public string? LastFolder { get; private set; }
        public Exception? Exception { get; set; }
        public void OpenFolder(string path)
        {
            LastFolder = path;
            if (Exception is not null) throw Exception;
        }
        public void OpenFile(string path)
        {
            if (Exception is not null) throw Exception;
        }
    }

    private sealed class AlwaysValidService : ISourceValidationService
    {
        public Task<SourceValidationResult> ValidateAsync(string path, string? declaredLabel, CancellationToken cancellationToken) =>
            Task.FromResult(ValidResult(path, declaredLabel, Path.GetFileName(path)));
    }

    private sealed class PathValidationService : ISourceValidationService
    {
        public Task<SourceValidationResult> ValidateAsync(string path, string? declaredLabel, CancellationToken cancellationToken)
        {
            if (path.EndsWith("invalid", StringComparison.OrdinalIgnoreCase))
                return Task.FromResult(SourceValidationResult.Invalid("schema rejected"));
            var hash = path.EndsWith("same", StringComparison.OrdinalIgnoreCase) ? "old" : Path.GetFileName(path);
            return Task.FromResult(ValidResult(path, declaredLabel, hash));
        }
    }

    private static SourceValidationResult ValidResult(string path, string? label, string hash) => SourceValidationResult.Valid(
        new(Path.GetFileName(path), label, false, DumpSourceKind.Directory, null, hash, "red4-rttidumper-json-v1"),
        new(1, 1, 1, 1));

    private sealed class PresenterTemporaryDirectory : IDisposable
    {
        public PresenterTemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-presenter-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }
        public string Path { get; }
        public string Create(string name)
        {
            var path = System.IO.Path.Combine(Path, name);
            Directory.CreateDirectory(path);
            return path;
        }
        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
