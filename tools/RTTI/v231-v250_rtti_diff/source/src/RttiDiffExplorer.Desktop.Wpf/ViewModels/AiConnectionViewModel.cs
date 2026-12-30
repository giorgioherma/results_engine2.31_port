using System.Windows;
using System.Windows.Threading;
using System.IO;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Cli.Integration.Codex;
using RttiDiffAnalyzer.Cli.Integration.Mcp;

namespace RttiDiffExplorer.Desktop.Wpf.ViewModels;

public interface IAiConnectionInteractionService
{
    string? ChooseProjectDirectory();
    void CopyText(string text);
}

public sealed record AllowedRootDisplay(string DisplayPath, string FullPath);

public sealed class AiConnectionViewModel : ObservableObject, IAiConnectionView
{
    private readonly IAiConnectionInteractionService _interaction;
    private readonly AiConnectionPresenter _presenter = null!;
    private readonly Dispatcher? _dispatcher;
    private CodexConnectionScope _scope;
    private string _status = "ConfigurationRequired";
    private string _message = "Connection status has not been checked.";
    private string? _projectPath;
    private bool _projectPathIsValid;
    private bool _canConnect;
    private bool _canVerify;
    private bool _canRepair;
    private bool _canDisconnect;
    private string? _preview;
    private string? _restartNotice;
    private IReadOnlyList<string> _tools = Array.Empty<string>();
    private IReadOnlyList<AllowedRootDisplay> _allowedRoots = Array.Empty<AllowedRootDisplay>();
    private string _genericJson = "";
    private string _genericToml = "";
    private string _agentsSnippet = "";
    private bool _rendering;

    public AiConnectionViewModel(ICodexMcpConnectionService service, GenericMcpConfigurationWriter writer,
        IAiConnectionInteractionService interaction, string executablePath, IReadOnlyList<string> allowedRoots)
    {
        _interaction = interaction ?? throw new ArgumentNullException(nameof(interaction));
        var applicationDispatcher = Application.Current?.Dispatcher;
        _dispatcher = applicationDispatcher?.CheckAccess() == true ? applicationDispatcher : null;
        LoadCommand = new AsyncCommand(_ => LoadAsync(CancellationToken.None));
        GlobalScopeCommand = new AsyncCommand(_ => { Scope = CodexConnectionScope.GlobalUser; return Task.CompletedTask; });
        ProjectScopeCommand = new AsyncCommand(_ => { Scope = CodexConnectionScope.Project; return Task.CompletedTask; });
        BrowseProjectCommand = new AsyncCommand(_ => { var path = _interaction.ChooseProjectDirectory(); if (path is not null) _presenter.SetProjectPath(path); return Task.CompletedTask; });
        PrepareConnectCommand = Prepare(AiConnectionAction.Connect);
        PrepareRepairCommand = Prepare(AiConnectionAction.Repair);
        PrepareDisconnectCommand = Prepare(AiConnectionAction.Disconnect);
        ConfirmCommand = new AsyncCommand(_ => _presenter.ConfirmAsync(true, CancellationToken.None), _ => ShowConfirmation);
        CancelConfirmationCommand = new AsyncCommand(_ => _presenter.ConfirmAsync(false, CancellationToken.None), _ => ShowConfirmation);
        VerifyCommand = new AsyncCommand(_ => _presenter.VerifyAsync(CancellationToken.None), _ => CanVerify);
        CopyJsonCommand = Copy(() => GenericJson);
        CopyTomlCommand = Copy(() => GenericToml);
        CopyAgentsCommand = Copy(() => AgentsSnippet);
        CopyAllowedRootCommand = new AsyncCommand(parameter => { if (parameter is AllowedRootDisplay root) _interaction.CopyText(root.FullPath); return Task.CompletedTask; });
        _presenter = new(service, writer, this, executablePath, allowedRoots);
    }

    public CodexConnectionScope Scope { get => _scope; set { if (SetProperty(ref _scope, value)) { OnPropertyChanged(nameof(IsGlobalScope)); OnPropertyChanged(nameof(IsProjectScope)); if (!_rendering) _presenter.SetScope(value); } } }
    public bool IsGlobalScope => Scope == CodexConnectionScope.GlobalUser;
    public bool IsProjectScope => Scope == CodexConnectionScope.Project;
    public string Status { get => _status; private set => SetProperty(ref _status, value); }
    public string Message { get => _message; private set => SetProperty(ref _message, value); }
    public string? ProjectPath { get => _projectPath; private set => SetProperty(ref _projectPath, value); }
    public bool ProjectPathIsValid { get => _projectPathIsValid; private set => SetProperty(ref _projectPathIsValid, value); }
    public bool CanConnect { get => _canConnect; private set => SetProperty(ref _canConnect, value); }
    public bool CanVerify { get => _canVerify; private set => SetProperty(ref _canVerify, value); }
    public bool CanRepair { get => _canRepair; private set => SetProperty(ref _canRepair, value); }
    public bool CanDisconnect { get => _canDisconnect; private set => SetProperty(ref _canDisconnect, value); }
    public string? Preview { get => _preview; private set { if (SetProperty(ref _preview, value)) OnPropertyChanged(nameof(ShowConfirmation)); } }
    public bool ShowConfirmation => Preview is not null;
    public string? RestartNotice { get => _restartNotice; private set => SetProperty(ref _restartNotice, value); }
    public IReadOnlyList<string> Tools { get => _tools; private set => SetProperty(ref _tools, value); }
    public IReadOnlyList<AllowedRootDisplay> AllowedRoots { get => _allowedRoots; private set => SetProperty(ref _allowedRoots, value); }
    public string GenericJson { get => _genericJson; private set => SetProperty(ref _genericJson, value); }
    public string GenericToml { get => _genericToml; private set => SetProperty(ref _genericToml, value); }
    public string AgentsSnippet { get => _agentsSnippet; private set => SetProperty(ref _agentsSnippet, value); }

    public AsyncCommand LoadCommand { get; }
    public AsyncCommand GlobalScopeCommand { get; }
    public AsyncCommand ProjectScopeCommand { get; }
    public AsyncCommand BrowseProjectCommand { get; }
    public AsyncCommand PrepareConnectCommand { get; }
    public AsyncCommand PrepareRepairCommand { get; }
    public AsyncCommand PrepareDisconnectCommand { get; }
    public AsyncCommand ConfirmCommand { get; }
    public AsyncCommand CancelConfirmationCommand { get; }
    public AsyncCommand VerifyCommand { get; }
    public AsyncCommand CopyJsonCommand { get; }
    public AsyncCommand CopyTomlCommand { get; }
    public AsyncCommand CopyAgentsCommand { get; }
    public AsyncCommand CopyAllowedRootCommand { get; }

    public Task LoadAsync(CancellationToken cancellationToken) => _presenter.LoadAsync(cancellationToken);

    public void UpdateAllowedRoots(IReadOnlyList<string> roots) => _presenter.UpdateAllowedRoots(roots);

    public void Render(AiConnectionViewState state) => RunOnUi(() =>
    {
        _rendering = true;
        try
        {
            Scope = state.Scope; Status = state.Status; Message = state.Message; ProjectPath = state.ProjectPath;
            ProjectPathIsValid = state.ProjectPathIsValid; CanConnect = state.CanConnect; CanVerify = state.CanVerify;
            CanRepair = state.CanRepair; CanDisconnect = state.CanDisconnect; Preview = state.Preview;
            RestartNotice = state.RestartNotice; Tools = state.Tools;
            AllowedRoots = state.AllowedRoots.Select(path => new AllowedRootDisplay(Redact(path), path)).ToArray();
            GenericJson = state.GenericJson; GenericToml = state.GenericToml; AgentsSnippet = state.AgentsSnippet;
        }
        finally { _rendering = false; }
        NotifyCommands();
    });

    private AsyncCommand Prepare(AiConnectionAction action) => new(_ => { _presenter.Prepare(action); return Task.CompletedTask; });
    private AsyncCommand Copy(Func<string> value) => new(_ => { _interaction.CopyText(value()); return Task.CompletedTask; });
    private static string Redact(string path)
    {
        var trimmed = Path.TrimEndingDirectorySeparator(path);
        var leaf = Path.GetFileName(trimmed);
        var parent = Path.GetFileName(Path.GetDirectoryName(trimmed));
        return string.IsNullOrEmpty(parent) ? leaf : $"…{Path.DirectorySeparatorChar}{parent}{Path.DirectorySeparatorChar}{leaf}";
    }
    private void NotifyCommands()
    {
        ConfirmCommand.NotifyCanExecuteChanged(); CancelConfirmationCommand.NotifyCanExecuteChanged(); VerifyCommand.NotifyCanExecuteChanged();
        PrepareConnectCommand.NotifyCanExecuteChanged(); PrepareRepairCommand.NotifyCanExecuteChanged(); PrepareDisconnectCommand.NotifyCanExecuteChanged();
    }
    private void RunOnUi(Action action) { if (_dispatcher is null || _dispatcher.CheckAccess()) action(); else _dispatcher.Invoke(action); }
}
