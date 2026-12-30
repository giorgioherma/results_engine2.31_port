using System.Windows;
using System.Windows.Threading;
using System.IO;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Gui.Pages;

namespace RttiDiffExplorer.Desktop.Wpf.ViewModels;

public sealed class ReportsViewModel : ObservableObject, IReportsView
{
    private readonly ReportsPresenter _presenter;
    private readonly Func<string, CancellationToken, Task> _exploreReportAsync;
    private readonly Dispatcher? _dispatcher;
    private IReadOnlyList<ReportItemViewState> _items = Array.Empty<ReportItemViewState>();
    private ReportItemViewState? _selectedReport;
    private string _message = "No report sets are available.";
    private string? _warning;

    public ReportsViewModel(
        string reportsRoot,
        IReportCatalogScanner scanner,
        IShellLocationLauncher shell,
        Func<string, CancellationToken, Task> exploreReportAsync)
        : this(reportsRoot, scanner, shell, exploreReportAsync, DecliningRemovalConfirmation.Instance, UnavailableRecycleBin.Instance)
    {
    }

    public ReportsViewModel(
        string reportsRoot,
        IReportCatalogScanner scanner,
        IShellLocationLauncher shell,
        Func<string, CancellationToken, Task> exploreReportAsync,
        IReportRemovalConfirmationService removalConfirmation,
        IReportRecycleBin recycleBin)
    {
        _exploreReportAsync = exploreReportAsync ?? throw new ArgumentNullException(nameof(exploreReportAsync));
        var applicationDispatcher = Application.Current?.Dispatcher;
        _dispatcher = applicationDispatcher?.CheckAccess() == true ? applicationDispatcher : null;
        _presenter = new(reportsRoot, scanner, shell, new ManagedReportRemovalGuard(), recycleBin, this);
        RefreshCommand = new AsyncCommand(_ => RefreshAsync(CancellationToken.None));
        OpenHtmlCommand = new AsyncCommand(_ =>
        {
            if (SelectedReport is not null) _presenter.OpenHtml(SelectedReport.DirectoryPath);
            return Task.CompletedTask;
        }, _ => SelectedReport?.CanOpenReport == true);
        OpenFolderCommand = new AsyncCommand(_ =>
        {
            if (SelectedReport is not null) _presenter.OpenFolder(SelectedReport.DirectoryPath);
            return Task.CompletedTask;
        }, _ => SelectedReport?.CanOpenFolder == true);
        ExploreSelectedCommand = new AsyncCommand(async _ =>
        {
            if (SelectedReport is not null)
                await _exploreReportAsync(SelectedReport.DirectoryPath, CancellationToken.None).ConfigureAwait(false);
        }, _ => SelectedReport?.Integrity == RttiDiffAnalyzer.Reports.ReportIntegrityState.Valid);
        RemoveCommand = new AsyncCommand(async _ =>
        {
            Warning = null;
            if (SelectedReport is null) return;
            var preparation = _presenter.PrepareRemoval(SelectedReport.DirectoryPath);
            if (preparation.Candidate is null)
            {
                Warning = preparation.ErrorMessage ?? "The selected report cannot be removed safely.";
                return;
            }

            if (!removalConfirmation.ConfirmRemoval(preparation.Candidate)) return;
            var result = await _presenter.RemoveAsync(preparation.Candidate, CancellationToken.None);
            if (result.Outcome == ReportRecycleOutcome.Removed)
            {
                ReportRemoved?.Invoke(this, EventArgs.Empty);
                return;
            }

            Warning = result.ErrorMessage ?? (result.Outcome == ReportRecycleOutcome.Cancelled
                ? "Report removal was cancelled."
                : "The report could not be moved to the Windows Recycle Bin.");
        }, _ => SelectedReport is not null);
    }

    public event EventHandler? ReportRemoved;

    public IReadOnlyList<ReportItemViewState> Items { get => _items; private set => SetProperty(ref _items, value); }
    public ReportItemViewState? SelectedReport
    {
        get => _selectedReport;
        set
        {
            if (!SetProperty(ref _selectedReport, value)) return;
            OpenHtmlCommand.NotifyCanExecuteChanged();
            OpenFolderCommand.NotifyCanExecuteChanged();
            ExploreSelectedCommand.NotifyCanExecuteChanged();
            RemoveCommand.NotifyCanExecuteChanged();
        }
    }
    public string Message { get => _message; private set => SetProperty(ref _message, value); }
    public string? Warning { get => _warning; private set => SetProperty(ref _warning, value); }
    public AsyncCommand RefreshCommand { get; }
    public AsyncCommand OpenHtmlCommand { get; }
    public AsyncCommand OpenFolderCommand { get; }
    public AsyncCommand ExploreSelectedCommand { get; }
    public AsyncCommand RemoveCommand { get; }

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        Warning = null;
        try { await _presenter.RefreshAsync(cancellationToken).ConfigureAwait(false); }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Warning = $"Unable to refresh reports: {exception.Message}";
        }
    }

    public void Render(ReportsViewState state) => RunOnUi(() =>
    {
        Items = state.Items;
        if (SelectedReport is not null && Items.All(item => !string.Equals(item.DirectoryPath, SelectedReport.DirectoryPath, StringComparison.OrdinalIgnoreCase)))
            SelectedReport = null;
        Message = state.Message;
    });

    private void RunOnUi(Action action)
    {
        if (_dispatcher is null || _dispatcher.CheckAccess()) action();
        else _dispatcher.Invoke(action);
    }

    private sealed class DecliningRemovalConfirmation : IReportRemovalConfirmationService
    {
        public static DecliningRemovalConfirmation Instance { get; } = new();
        public bool ConfirmRemoval(ReportRemovalCandidate candidate) => false;
    }

    private sealed class UnavailableRecycleBin : IReportRecycleBin
    {
        public static UnavailableRecycleBin Instance { get; } = new();

        public Task<ReportRecycleResult> RecycleAsync(string directoryPath, CancellationToken cancellationToken) =>
            Task.FromResult(new ReportRecycleResult(ReportRecycleOutcome.Failed, "Report removal is not configured."));
    }
}
