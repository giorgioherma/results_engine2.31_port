using System.Windows;
using System.Windows.Threading;
using System.IO;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Gui.Pages;

namespace RttiDiffExplorer.Desktop.Wpf.ViewModels;

public sealed class DashboardViewModel : ObservableObject, IDashboardView
{
    private readonly IWorkspaceRootProvider _workspaceRoots;
    private readonly IShellLocationLauncher _shell;
    private readonly Action<ShellPage> _navigate;
    private readonly DashboardPresenter _presenter;
    private readonly Dispatcher? _dispatcher;
    private bool _isLoading;
    private int _dumpCount;
    private int _validDumpCount;
    private int _reportCount;
    private string? _latestReportName;
    private bool _showNoDumpAction;
    private bool _canStartComparison;
    private string _message = "Loading RTTI workspace...";
    private string? _errorMessage;

    public DashboardViewModel(
        string dumpsRoot,
        string reportsRoot,
        IDumpLibraryScanner dumps,
        IReportCatalogScanner reports,
        IShellLocationLauncher shell,
        Action<ShellPage> navigate)
        : this(new FixedWorkspaceRootProvider(dumpsRoot), reportsRoot, dumps, reports, shell, navigate)
    {
    }

    public DashboardViewModel(
        IWorkspaceRootProvider workspaceRoots,
        string reportsRoot,
        IDumpLibraryScanner dumps,
        IReportCatalogScanner reports,
        IShellLocationLauncher shell,
        Action<ShellPage> navigate)
    {
        _workspaceRoots = workspaceRoots ?? throw new ArgumentNullException(nameof(workspaceRoots));
        ArgumentException.ThrowIfNullOrWhiteSpace(reportsRoot);
        _shell = shell ?? throw new ArgumentNullException(nameof(shell));
        _navigate = navigate ?? throw new ArgumentNullException(nameof(navigate));
        var applicationDispatcher = Application.Current?.Dispatcher;
        _dispatcher = applicationDispatcher?.CheckAccess() == true ? applicationDispatcher : null;
        _presenter = new(_workspaceRoots, Path.GetFullPath(reportsRoot), dumps, reports, this);
        RefreshCommand = new AsyncCommand(_ => RefreshAsync(CancellationToken.None), _ => !IsLoading);
        OpenDumpsCommand = new AsyncCommand(_ =>
        {
            OpenDumpsFolder();
            return Task.CompletedTask;
        });
        StartComparisonCommand = new AsyncCommand(_ =>
        {
            _navigate(ShellPage.Compare);
            return Task.CompletedTask;
        }, _ => CanStartComparison);
    }

    public bool IsLoading { get => _isLoading; private set => SetProperty(ref _isLoading, value); }
    public int DumpCount { get => _dumpCount; private set => SetProperty(ref _dumpCount, value); }
    public int ValidDumpCount { get => _validDumpCount; private set => SetProperty(ref _validDumpCount, value); }
    public int ReportCount { get => _reportCount; private set => SetProperty(ref _reportCount, value); }
    public string? LatestReportName { get => _latestReportName; private set => SetProperty(ref _latestReportName, value); }
    public bool ShowNoDumpAction { get => _showNoDumpAction; private set => SetProperty(ref _showNoDumpAction, value); }
    public bool CanStartComparison { get => _canStartComparison; private set => SetProperty(ref _canStartComparison, value); }
    public string Message { get => _message; private set => SetProperty(ref _message, value); }
    public string? ErrorMessage { get => _errorMessage; private set => SetProperty(ref _errorMessage, value); }
    public AsyncCommand RefreshCommand { get; }
    public AsyncCommand OpenDumpsCommand { get; }
    public AsyncCommand StartComparisonCommand { get; }

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        IsLoading = true;
        ErrorMessage = null;
        RefreshCommand.NotifyCanExecuteChanged();
        try
        {
            await _presenter.RefreshAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            ErrorMessage = "Dashboard refresh cancelled.";
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            ErrorMessage = $"Unable to refresh dashboard: {exception.Message}";
        }
        finally
        {
            RunOnUi(() =>
            {
                IsLoading = false;
                RefreshCommand.NotifyCanExecuteChanged();
            });
        }
    }

    public void Render(DashboardViewState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        RunOnUi(() =>
        {
            DumpCount = state.DumpCount;
            ValidDumpCount = state.ValidDumpCount;
            ReportCount = state.ReportCount;
            LatestReportName = state.LatestReport?.DisplayName;
            ShowNoDumpAction = state.ShowNoDumpAction;
            CanStartComparison = state.CanStartComparison;
            Message = state.Message;
            StartComparisonCommand.NotifyCanExecuteChanged();
        });
    }

    private void OpenDumpsFolder()
    {
        try
        {
            _shell.OpenFolder(_workspaceRoots.DumpsRoot);
            ErrorMessage = null;
        }
        catch (Exception exception)
        {
            ErrorMessage = $"Unable to open dumps folder: {exception.Message}";
        }
    }

    private void RunOnUi(Action action)
    {
        if (_dispatcher is null || _dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            _dispatcher.Invoke(action);
        }
    }

    private sealed class FixedWorkspaceRootProvider(string root) : IWorkspaceRootProvider
    {
        public string DumpsRoot { get; } = Path.GetFullPath(root);
    }
}
