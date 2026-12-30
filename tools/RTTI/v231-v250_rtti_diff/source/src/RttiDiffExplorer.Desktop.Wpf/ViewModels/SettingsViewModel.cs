using System.Windows;
using System.Windows.Threading;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Gui.Pages;

namespace RttiDiffExplorer.Desktop.Wpf.ViewModels;

public interface IConfirmationService
{
    bool ConfirmReset(GuiSettings settings);
}

public sealed class SettingsViewModel : ObservableObject, ISettingsView
{
    private readonly SettingsPresenter _presenter;
    private readonly IGuiDialogService _dialogs;
    private readonly IConfirmationService _confirmation;
    private readonly IShellLocationLauncher _shell;
    private readonly Dispatcher? _dispatcher;
    private IReadOnlyList<AllowedRootViewState> _roots = Array.Empty<AllowedRootViewState>();
    private AllowedRootViewState? _selectedRoot;
    private string _message = "Settings have not been loaded.";
    private string? _warning;
    private string _effectiveDumpsRoot = string.Empty;
    private bool _usesDefaultDumpsRoot = true;

    public SettingsViewModel(
        ApplicationPaths paths,
        GuiSettingsStore store,
        IGuiDialogService dialogs,
        IConfirmationService confirmation)
        : this(paths, store, dialogs, confirmation, NoOpShellLocationLauncher.Instance)
    {
    }

    public SettingsViewModel(
        ApplicationPaths paths,
        GuiSettingsStore store,
        IGuiDialogService dialogs,
        IConfirmationService confirmation,
        IShellLocationLauncher shell)
    {
        _dialogs = dialogs;
        _confirmation = confirmation;
        _shell = shell;
        var applicationDispatcher = Application.Current?.Dispatcher;
        _dispatcher = applicationDispatcher?.CheckAccess() == true ? applicationDispatcher : null;
        _presenter = new(paths, store, this);
        LoadCommand = new AsyncCommand(_ => LoadAsync(CancellationToken.None));
        AddRootCommand = new AsyncCommand(async _ =>
        {
            var root = _dialogs.BrowseAllowedDirectory();
            if (!string.IsNullOrWhiteSpace(root) && await _presenter.AddRootAsync(root, CancellationToken.None))
                PublishSettingsChanged();
        });
        RemoveRootCommand = new AsyncCommand(async _ =>
        {
            if (SelectedRoot is not null && await _presenter.RemoveRootAsync(SelectedRoot.Path, CancellationToken.None))
                PublishSettingsChanged();
        }, _ => SelectedRoot is { IsManaged: false });
        ResetCommand = new AsyncCommand(async _ =>
        {
            if (_confirmation.ConfirmReset(CurrentSettings))
            {
                await _presenter.ResetAsync(CancellationToken.None);
                PublishSettingsChanged();
            }
        });
        ChangeDumpsRootCommand = new AsyncCommand(async _ =>
        {
            var root = _dialogs.BrowseDumpsRoot(EffectiveDumpsRoot);
            if (!string.IsNullOrWhiteSpace(root) &&
                await _presenter.ChangeDumpsRootAsync(root, CancellationToken.None))
                PublishSettingsChanged();
        });
        OpenDumpsRootCommand = new AsyncCommand(_ =>
        {
            _shell.OpenFolder(EffectiveDumpsRoot);
            return Task.CompletedTask;
        });
        ResetDumpsRootCommand = new AsyncCommand(async _ =>
        {
            if (UsesDefaultDumpsRoot) return;
            await _presenter.ResetDumpsRootAsync(CancellationToken.None);
            PublishSettingsChanged();
        }, _ => !UsesDefaultDumpsRoot);
    }

    public event EventHandler<GuiSettings>? SettingsChanged;

    public IReadOnlyList<AllowedRootViewState> Roots { get => _roots; private set => SetProperty(ref _roots, value); }
    public GuiSettings CurrentSettings => _presenter.CurrentSettings;
    public AllowedRootViewState? SelectedRoot
    {
        get => _selectedRoot;
        set
        {
            if (!SetProperty(ref _selectedRoot, value)) return;
            RemoveRootCommand.NotifyCanExecuteChanged();
        }
    }
    public string Message { get => _message; private set => SetProperty(ref _message, value); }
    public string? Warning { get => _warning; private set => SetProperty(ref _warning, value); }
    public string EffectiveDumpsRoot { get => _effectiveDumpsRoot; private set => SetProperty(ref _effectiveDumpsRoot, value); }
    public bool UsesDefaultDumpsRoot
    {
        get => _usesDefaultDumpsRoot;
        private set
        {
            if (!SetProperty(ref _usesDefaultDumpsRoot, value)) return;
            ResetDumpsRootCommand.NotifyCanExecuteChanged();
        }
    }
    public AsyncCommand LoadCommand { get; }
    public AsyncCommand AddRootCommand { get; }
    public AsyncCommand RemoveRootCommand { get; }
    public AsyncCommand ResetCommand { get; }
    public AsyncCommand ChangeDumpsRootCommand { get; }
    public AsyncCommand OpenDumpsRootCommand { get; }
    public AsyncCommand ResetDumpsRootCommand { get; }

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        await _presenter.LoadAsync(cancellationToken);
        PublishSettingsChanged();
    }

    public void Render(SettingsViewState state) => RunOnUi(() =>
    {
        Roots = state.Roots;
        if (SelectedRoot is not null && Roots.All(root => !string.Equals(root.Path, SelectedRoot.Path, StringComparison.OrdinalIgnoreCase)))
            SelectedRoot = null;
        Message = state.Message;
        Warning = state.Warning;
        EffectiveDumpsRoot = state.EffectiveDumpsRoot;
        UsesDefaultDumpsRoot = state.UsesDefaultDumpsRoot;
    });

    private void RunOnUi(Action action)
    {
        if (_dispatcher is null || _dispatcher.CheckAccess()) action();
        else _dispatcher.Invoke(action);
    }

    private void PublishSettingsChanged() => SettingsChanged?.Invoke(this, CurrentSettings);

    private sealed class NoOpShellLocationLauncher : IShellLocationLauncher
    {
        public static NoOpShellLocationLauncher Instance { get; } = new();
        public void OpenFolder(string path) { }
        public void OpenFile(string path) { }
    }
}
