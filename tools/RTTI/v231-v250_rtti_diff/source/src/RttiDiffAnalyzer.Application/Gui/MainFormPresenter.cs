using RttiDiffAnalyzer.Discovery;

namespace RttiDiffAnalyzer.Cli.Gui;

public enum SourceSlot { Old, New }

public static class GuiActionLabels
{
    public const string OpenDumpsFolder = "&Open dumps folder";
    public const string Refresh = "&Refresh";
    public const string Browse = "&Browse...";
    public const string Compare = "&Compare";
    public const string Cancel = "&Cancel";
}

public sealed record SourceCardViewState(
    string? Path, string? DeclaredLabel, SourceValidationStatus Status, string? SourceKind,
    string? Fingerprint, SourceEntityCounts? Counts, string? Diagnostic, string? LabelNotice);

public sealed record GuiComparisonSummary(
    int Total, int Breaking, int ReviewRequired, int Compatible, int Informational,
    string OutputDirectory, string? HtmlReportPath)
{
    public bool CanOpenHtml => !string.IsNullOrWhiteSpace(HtmlReportPath);
    public bool CanOpenFolder => !string.IsNullOrWhiteSpace(OutputDirectory);
}

public sealed record MainFormViewState(
    IReadOnlyList<DumpCandidate> Candidates,
    bool ShowEmptyState,
    string? EmptyStateMessage,
    SourceCardViewState OldSource,
    SourceCardViewState NewSource,
    string? OutputPath,
    CliReportFormat Format,
    bool OpenAfterRun,
    bool CanCompare,
    bool IsComparing,
    bool CanCancel,
    bool CompactLayout,
    string StatusText,
    string? Warning,
    GuiComparisonSummary? Result);

public interface IMainFormView { void Render(MainFormViewState state); }
public interface IGuiDialogService
{
    string? BrowseSource();
    string? BrowseSource(string initialDirectory) => BrowseSource();
    string? BrowseOutputDirectory();
    string? BrowseAllowedDirectory() => BrowseOutputDirectory();
    string? BrowseDumpsRoot(string initialDirectory) => BrowseAllowedDirectory();
}

public sealed class MainFormPresenter : IDisposable
{
    private const string EmptyMessage = "No RTTI dumps detected. Place a compatible dump folder or ZIP in the folder below, then return and refresh.";
    private readonly ApplicationPaths _paths;
    private readonly IWorkspaceRootProvider _workspaceRoots;
    private readonly IDumpLibraryScanner _scanner;
    private readonly SourceSelectionController _old;
    private readonly SourceSelectionController _new;
    private readonly IGuiDialogService _dialogs;
    private readonly IShellLocationLauncher _shell;
    private readonly IMainFormView _view;
    private readonly Func<DateTimeOffset> _clock;
    private readonly GuiComparisonController _comparison;
    private IReadOnlyList<DumpCandidate> _candidates = Array.Empty<DumpCandidate>();
    private string? _outputPath;
    private CliReportFormat _format = CliReportFormat.All;
    private bool _openAfterRun = true;
    private bool _isComparing;
    private bool _compactLayout;
    private string _status = "Ready";
    private string? _warning;
    private GuiComparisonSummary? _result;
    private CancellationTokenSource? _comparisonCancellation;
    private bool _disposed;

    public MainFormPresenter(ApplicationPaths paths, IDumpLibraryScanner scanner,
        SourceSelectionController oldController, SourceSelectionController newController,
        IGuiDialogService dialogs, IShellLocationLauncher shell, IMainFormView view,
        Func<DateTimeOffset>? clock = null,
        GuiComparisonController? comparison = null)
        : this(paths, new WorkspaceRootProvider(paths), scanner, oldController, newController,
            dialogs, shell, view, clock, comparison)
    {
    }

    public MainFormPresenter(ApplicationPaths paths, IWorkspaceRootProvider workspaceRoots, IDumpLibraryScanner scanner,
        SourceSelectionController oldController, SourceSelectionController newController,
        IGuiDialogService dialogs, IShellLocationLauncher shell, IMainFormView view,
        Func<DateTimeOffset>? clock = null,
        GuiComparisonController? comparison = null)
    {
        _paths = paths; _scanner = scanner; _old = oldController; _new = newController;
        _workspaceRoots = workspaceRoots;
        _dialogs = dialogs; _shell = shell; _view = view; _clock = clock ?? (() => DateTimeOffset.Now);
        _comparison = comparison ?? new GuiComparisonController(
            new RttiDiffAnalyzer.Workflow.ComparisonWorkflow(),
            NoOpHtmlReportLauncher.Instance);
        _old.StateChanged += OnSourceChanged;
        _new.StateChanged += OnSourceChanged;
        Render();
    }

    public Task InitializeAsync(CancellationToken cancellationToken) => RefreshAsync(cancellationToken);

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        _status = "Scanning managed dumps..."; Render();
        _candidates = await _scanner.ScanAsync(_workspaceRoots.DumpsRoot, cancellationToken).ConfigureAwait(false);
        _status = _candidates.Count == 0 ? "No managed dumps detected" : $"{_candidates.Count} dump candidate(s)";
        Render();
    }

    public async Task BrowseSourceAsync(SourceSlot slot, CancellationToken cancellationToken)
    {
        var path = _dialogs.BrowseSource(_workspaceRoots.DumpsRoot);
        if (!string.IsNullOrWhiteSpace(path)) await SelectSourceAsync(slot, path, null, cancellationToken).ConfigureAwait(false);
        await RefreshAsync(cancellationToken).ConfigureAwait(false);
    }

    public Task SelectSourceAsync(SourceSlot slot, string path, string? label, CancellationToken cancellationToken) =>
        Controller(slot).SelectAsync(path, label, cancellationToken);

    public Task SetDeclaredLabelAsync(SourceSlot slot, string? label, CancellationToken cancellationToken)
    {
        var path = Controller(slot).State.Path;
        return path is null ? Task.CompletedTask : Controller(slot).SelectAsync(path, label, cancellationToken);
    }

    public void ClearSource(SourceSlot slot) { Controller(slot).Clear(); }
    public void SwapSources() { _old.Swap(_new); _outputPath = null; EnsureOutputSuggestion(); Render(); }
    public void SetOutputPath(string? path) { _outputPath = string.IsNullOrWhiteSpace(path) ? null : Path.GetFullPath(path); Render(); }
    public void SetFormat(CliReportFormat format) { _format = format; Render(); }
    public void SetOpenAfterRun(bool value) { _openAfterRun = value; Render(); }

    public void SetViewportWidth(int logicalWidth)
    {
        var compact = logicalWidth < 980;
        if (_compactLayout == compact) return;
        _compactLayout = compact;
        Render();
    }

    public void BrowseOutput()
    {
        var path = _dialogs.BrowseOutputDirectory();
        if (!string.IsNullOrWhiteSpace(path)) SetOutputPath(path);
    }

    public void OpenDumpsFolder() => OpenShell(() => _shell.OpenFolder(_workspaceRoots.DumpsRoot));
    public void OpenReportFolder() { if (_result is not null) OpenShell(() => _shell.OpenFolder(_result.OutputDirectory)); }
    public void OpenHtmlReport() { if (_result?.HtmlReportPath is not null) OpenShell(() => _shell.OpenFile(_result.HtmlReportPath)); }

    public void BeginComparison(CancellationTokenSource cancellation)
    {
        _comparisonCancellation = cancellation; _isComparing = true; _status = "Comparing RTTI snapshots..."; _result = null; Render();
    }
    public void CancelComparison() { _comparisonCancellation?.Cancel(); _status = "Cancelling comparison..."; Render(); }
    public void CompleteComparison(GuiComparisonSummary summary)
    {
        _comparisonCancellation = null; _isComparing = false; _status = "Comparison complete"; _result = summary; Render();
    }

    public async Task RunComparisonAsync(CancellationToken cancellationToken)
    {
        if (!CanCompare() || _outputPath is null) return;
        var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        BeginComparison(linked);
        try
        {
            var progress = new Progress<GuiProgress>(value => { _status = value.Message; Render(); });
            var result = await _comparison.RunAsync(new(
                _old.State, _new.State, _outputPath, _format, _openAfterRun), progress, linked.Token).ConfigureAwait(false);
            if (result.Success && result.Summary is not null && result.OutputDirectory is not null)
            {
                _outputPath = result.OutputDirectory;
                CompleteComparison(new(
                    result.Summary.Total,
                    Count(result.Summary, RttiDiffAnalyzer.Model.ChangeSeverity.Breaking),
                    Count(result.Summary, RttiDiffAnalyzer.Model.ChangeSeverity.ReviewRequired),
                    Count(result.Summary, RttiDiffAnalyzer.Model.ChangeSeverity.Compatible),
                    Count(result.Summary, RttiDiffAnalyzer.Model.ChangeSeverity.Informational),
                    result.OutputDirectory, result.HtmlReportPath));
                _warning = result.Warning;
            }
            else
            {
                _comparisonCancellation = null; _isComparing = false;
                _status = result.Cancelled ? "Comparison cancelled" : "Comparison failed";
                _warning = result.Diagnostic;
                Render();
            }
        }
        finally
        {
            _comparisonCancellation = null;
            _isComparing = false;
            linked.Dispose();
            Render();
        }
    }

    private void OnSourceChanged(object? sender, SourceCardState state)
    {
        _outputPath = null; EnsureOutputSuggestion(); Render();
    }

    private void EnsureOutputSuggestion()
    {
        if (_outputPath is null && _old.State.Status == SourceValidationStatus.Valid && _new.State.Status == SourceValidationStatus.Valid)
            _outputPath = ReportDestinationPlanner.Suggest(_old.State, _new.State, _paths.Reports, _clock());
    }

    private void OpenShell(Action action)
    {
        try { action(); _warning = null; }
        catch (Exception exception) { _warning = $"Unable to open location: {exception.Message}"; }
        Render();
    }

    private void Render()
    {
        if (_disposed) return;
        EnsureOutputSuggestion();
        _view.Render(new(_candidates, _candidates.Count == 0, _candidates.Count == 0 ? EmptyMessage : null,
            Card(_old.State), Card(_new.State), _outputPath, _format, _openAfterRun,
            !_isComparing && CanCompare(), _isComparing, _isComparing, _compactLayout, _status, _warning, _result));
    }

    private bool CanCompare()
    {
        if (_old.State.Status != SourceValidationStatus.Valid || _new.State.Status != SourceValidationStatus.Valid ||
            SourceSelectionController.RepresentsSameSource(_old.State, _new.State) || _outputPath is null) return false;
        try
        {
            CliOutputSafety.Validate(new(_old.State.Path, _new.State.Path, null, null, _outputPath,
                _format, false, false, false, false, false, false));
            return true;
        }
        catch { return false; }
    }

    private static SourceCardViewState Card(SourceCardState state) => new(
        state.Path, state.DeclaredLabel, state.Status, state.SourceKind?.ToString(), state.Identity?.ContentHash,
        state.Counts, state.Diagnostic,
        state.DeclaredLabel is null ? null : "User-declared label (unverified)");

    private SourceSelectionController Controller(SourceSlot slot) => slot == SourceSlot.Old ? _old : _new;

    private static int Count(RttiDiffAnalyzer.Reporting.DiffSummary summary, RttiDiffAnalyzer.Model.ChangeSeverity severity) =>
        summary.BySeverity.TryGetValue(severity, out var value) ? value : 0;

    public void Dispose()
    {
        if (_disposed) return; _disposed = true;
        _old.StateChanged -= OnSourceChanged; _new.StateChanged -= OnSourceChanged;
        _comparisonCancellation?.Cancel();
    }

    private sealed class NoOpHtmlReportLauncher : IHtmlReportLauncher
    {
        public static NoOpHtmlReportLauncher Instance { get; } = new();

        public void Open(string path) { }
    }
}
