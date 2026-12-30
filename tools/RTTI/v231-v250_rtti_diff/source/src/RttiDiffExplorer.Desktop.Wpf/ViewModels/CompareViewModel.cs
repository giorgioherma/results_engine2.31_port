using System.Windows;
using System.Windows.Threading;
using RttiDiffAnalyzer.Cli;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Discovery;

namespace RttiDiffExplorer.Desktop.Wpf.ViewModels;

public sealed class CompareViewModel : ObservableObject, IMainFormView, IDisposable
{
    private readonly SourceSelectionController _oldController;
    private readonly SourceSelectionController _newController;
    private readonly MainFormPresenter _presenter = null!;
    private readonly Dispatcher? _dispatcher;
    private IReadOnlyList<DumpCandidate> _candidates = Array.Empty<DumpCandidate>();
    private SourceCardViewState _oldSource = EmptySource();
    private SourceCardViewState _newSource = EmptySource();
    private bool _showEmptyState;
    private string? _emptyStateMessage;
    private string? _outputPath;
    private CliReportFormat _format = CliReportFormat.All;
    private bool _openAfterRun = true;
    private bool _canCompare;
    private bool _isComparing;
    private bool _canCancel;
    private string _statusText = "Ready";
    private string? _warning;
    private GuiComparisonSummary? _result;
    private bool _rendering;
    private bool _disposed;

    public event EventHandler? ComparisonCompleted;

    public CompareViewModel(
        ApplicationPaths paths,
        IDumpLibraryScanner scanner,
        ISourceValidationService validation,
        IGuiDialogService dialogs,
        IShellLocationLauncher shell,
        GuiComparisonController comparison,
        Func<DateTimeOffset>? clock = null)
        : this(paths, new WorkspaceRootProvider(paths), scanner, validation, dialogs, shell, comparison, clock)
    {
    }

    public CompareViewModel(
        ApplicationPaths paths,
        IWorkspaceRootProvider workspaceRoots,
        IDumpLibraryScanner scanner,
        ISourceValidationService validation,
        IGuiDialogService dialogs,
        IShellLocationLauncher shell,
        GuiComparisonController comparison,
        Func<DateTimeOffset>? clock = null)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var applicationDispatcher = Application.Current?.Dispatcher;
        _dispatcher = applicationDispatcher?.CheckAccess() == true ? applicationDispatcher : null;
        _oldController = new(validation);
        _newController = new(validation);

        BrowseOldCommand = new AsyncCommand(_ => _presenter.BrowseSourceAsync(SourceSlot.Old, CancellationToken.None));
        BrowseNewCommand = new AsyncCommand(_ => _presenter.BrowseSourceAsync(SourceSlot.New, CancellationToken.None));
        ClearOldCommand = new AsyncCommand(_ =>
        {
            _presenter.ClearSource(SourceSlot.Old);
            return Task.CompletedTask;
        });
        ClearNewCommand = new AsyncCommand(_ =>
        {
            _presenter.ClearSource(SourceSlot.New);
            return Task.CompletedTask;
        });
        SwapCommand = new AsyncCommand(_ =>
        {
            _presenter.SwapSources();
            return Task.CompletedTask;
        });
        BrowseOutputCommand = new AsyncCommand(_ =>
        {
            _presenter.BrowseOutput();
            return Task.CompletedTask;
        });
        CompareCommand = new AsyncCommand(
            _ => _presenter.RunComparisonAsync(CancellationToken.None),
            _ => CanCompare && !IsComparing);
        CancelCommand = new AsyncCommand(_ =>
        {
            _presenter.CancelComparison();
            return Task.CompletedTask;
        }, _ => CanCancel);
        RefreshCommand = new AsyncCommand(_ => _presenter.RefreshAsync(CancellationToken.None));
        OpenDumpsCommand = new AsyncCommand(_ =>
        {
            _presenter.OpenDumpsFolder();
            return Task.CompletedTask;
        });
        OpenReportCommand = new AsyncCommand(_ =>
        {
            _presenter.OpenReportFolder();
            return Task.CompletedTask;
        }, _ => Result?.CanOpenFolder == true);
        OpenHtmlCommand = new AsyncCommand(_ =>
        {
            _presenter.OpenHtmlReport();
            return Task.CompletedTask;
        }, _ => Result?.CanOpenHtml == true);

        _presenter = new(
            paths,
            workspaceRoots,
            scanner,
            _oldController,
            _newController,
            dialogs,
            shell,
            this,
            clock,
            comparison);
    }

    public IReadOnlyList<DumpCandidate> Candidates { get => _candidates; private set => SetProperty(ref _candidates, value); }
    public SourceCardViewState OldSource { get => _oldSource; private set => SetProperty(ref _oldSource, value); }
    public SourceCardViewState NewSource { get => _newSource; private set => SetProperty(ref _newSource, value); }
    public bool ShowEmptyState { get => _showEmptyState; private set => SetProperty(ref _showEmptyState, value); }
    public string? EmptyStateMessage { get => _emptyStateMessage; private set => SetProperty(ref _emptyStateMessage, value); }
    public string? OutputPath
    {
        get => _outputPath;
        set
        {
            if (!SetProperty(ref _outputPath, value) || _rendering)
            {
                return;
            }

            _presenter.SetOutputPath(value);
        }
    }
    public CliReportFormat Format
    {
        get => _format;
        set
        {
            if (!SetProperty(ref _format, value) || _rendering)
            {
                return;
            }

            _presenter.SetFormat(value);
        }
    }
    public bool OpenAfterRun
    {
        get => _openAfterRun;
        set
        {
            if (!SetProperty(ref _openAfterRun, value) || _rendering)
            {
                return;
            }

            _presenter.SetOpenAfterRun(value);
        }
    }
    public bool CanCompare { get => _canCompare; private set => SetProperty(ref _canCompare, value); }
    public bool IsComparing { get => _isComparing; private set => SetProperty(ref _isComparing, value); }
    public bool CanCancel { get => _canCancel; private set => SetProperty(ref _canCancel, value); }
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }
    public string? Warning { get => _warning; private set => SetProperty(ref _warning, value); }
    public GuiComparisonSummary? Result { get => _result; private set => SetProperty(ref _result, value); }

    public AsyncCommand BrowseOldCommand { get; }
    public AsyncCommand BrowseNewCommand { get; }
    public AsyncCommand ClearOldCommand { get; }
    public AsyncCommand ClearNewCommand { get; }
    public AsyncCommand SwapCommand { get; }
    public AsyncCommand BrowseOutputCommand { get; }
    public AsyncCommand CompareCommand { get; }
    public AsyncCommand CancelCommand { get; }
    public AsyncCommand RefreshCommand { get; }
    public AsyncCommand OpenDumpsCommand { get; }
    public AsyncCommand OpenReportCommand { get; }
    public AsyncCommand OpenHtmlCommand { get; }

    public Task InitializeAsync(CancellationToken cancellationToken) => _presenter.InitializeAsync(cancellationToken);

    public void Render(MainFormViewState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        RunOnUi(() =>
        {
            var previousOutputDirectory = Result?.OutputDirectory;
            _rendering = true;
            try
            {
                Candidates = state.Candidates;
                ShowEmptyState = state.ShowEmptyState;
                EmptyStateMessage = state.EmptyStateMessage;
                OldSource = state.OldSource;
                NewSource = state.NewSource;
                OutputPath = state.OutputPath;
                Format = state.Format;
                OpenAfterRun = state.OpenAfterRun;
                CanCompare = state.CanCompare;
                IsComparing = state.IsComparing;
                CanCancel = state.CanCancel;
                StatusText = state.StatusText;
                Warning = state.Warning;
                Result = state.Result;
            }
            finally
            {
                _rendering = false;
            }

            NotifyCommands();
            if (state.Result is not null && !string.Equals(previousOutputDirectory, state.Result.OutputDirectory, StringComparison.OrdinalIgnoreCase))
                ComparisonCompleted?.Invoke(this, EventArgs.Empty);
        });
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _presenter.Dispose();
        _oldController.Dispose();
        _newController.Dispose();
    }

    private void NotifyCommands()
    {
        CompareCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
        OpenReportCommand.NotifyCanExecuteChanged();
        OpenHtmlCommand.NotifyCanExecuteChanged();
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

    private static SourceCardViewState EmptySource() =>
        new(null, null, SourceValidationStatus.NotChecked, null, null, null, null, null);
}
