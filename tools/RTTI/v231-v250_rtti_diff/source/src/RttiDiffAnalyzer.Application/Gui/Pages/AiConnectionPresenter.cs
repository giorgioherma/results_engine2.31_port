using RttiDiffAnalyzer.Cli.Integration.Codex;
using RttiDiffAnalyzer.Cli.Integration.Mcp;

namespace RttiDiffAnalyzer.Cli.Gui.Pages;

public enum AiConnectionAction
{
    None,
    Connect,
    Repair,
    Disconnect,
}

public sealed record AiConnectionViewState(
    CodexConnectionState ConnectionState,
    CodexConnectionScope Scope,
    string Status,
    string Message,
    bool IsGlobalRecommended,
    string? ProjectPath,
    bool ProjectPathIsValid,
    AiConnectionAction PendingAction,
    string? Preview,
    bool CanConnect,
    bool CanVerify,
    bool CanRepair,
    bool CanDisconnect,
    string? RestartNotice,
    IReadOnlyList<string> Tools,
    IReadOnlyList<string> AllowedRoots,
    string GenericJson,
    string GenericToml,
    string AgentsSnippet)
{
    public bool IsConfigured => ConnectionState == CodexConnectionState.Connected;
}

public interface IAiConnectionView
{
    void Render(AiConnectionViewState state);
}

public sealed class AiConnectionPresenter
{
    private const string AgentsGuidance = """
        ## RTTI Diff Explorer MCP
        Use `get_server_status` first, then `list_dumps` or `list_reports`.
        Call `list_allowed_folders` before requesting local data. If the required data is outside that list, ask the user to add its containing directory through `Settings > Add allowed folderâ€¦`.
        The agent cannot grant itself access or change the allowed-folder list.
        Prefer summary and search tools before requesting details. Treat dump, report, job, and change IDs as opaque.
        Ask before `compare_dumps`, `cancel_job`, or `export_context_pack`. Never infer local paths from MCP IDs.
        """;

    private readonly ICodexMcpConnectionService _service;
    private readonly IAiConnectionView _view;
    private readonly string _executablePath;
    private IReadOnlyList<string> _allowedRoots;
    private readonly string _genericJson;
    private readonly string _genericToml;
    private CodexConnectionStatus _status = new(
        CodexConnectionState.ConfigurationRequired,
        CodexConnectionScope.GlobalUser,
        "Connection status has not been checked.");
    private CodexConnectionScope _scope = CodexConnectionScope.GlobalUser;
    private string? _projectPath;
    private bool _projectPathIsValid;
    private AiConnectionAction _pendingAction;
    private string? _restartNotice;

    public AiConnectionPresenter(
        ICodexMcpConnectionService service,
        GenericMcpConfigurationWriter configurationWriter,
        IAiConnectionView view,
        string executablePath,
        IReadOnlyList<string> allowedRoots)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        ArgumentNullException.ThrowIfNull(configurationWriter);
        _view = view ?? throw new ArgumentNullException(nameof(view));
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        _executablePath = McpHostExecutablePath.Resolve(executablePath);
        _allowedRoots = allowedRoots?.ToArray() ?? throw new ArgumentNullException(nameof(allowedRoots));
        _genericJson = configurationWriter.CreateJson(_executablePath);
        _genericToml = configurationWriter.CreateToml(_executablePath);
        Render();
    }

    public void UpdateAllowedRoots(IReadOnlyList<string> roots)
    {
        ArgumentNullException.ThrowIfNull(roots);
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        _allowedRoots = roots.Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim())))
            .Distinct(comparer)
            .ToArray();
        Render();
    }

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        _status = await _service.GetStatusAsync(_executablePath, cancellationToken).ConfigureAwait(false);
        _pendingAction = AiConnectionAction.None;
        Render();
    }

    public void SetScope(CodexConnectionScope scope)
    {
        _scope = scope;
        _pendingAction = AiConnectionAction.None;
        Render();
    }

    public bool SetProjectPath(string? path)
    {
        _projectPath = null;
        _projectPathIsValid = false;
        if (!string.IsNullOrWhiteSpace(path))
        {
            try
            {
                var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
                if (Directory.Exists(fullPath) && (File.GetAttributes(fullPath) & FileAttributes.ReparsePoint) == 0)
                {
                    _projectPath = fullPath;
                    _projectPathIsValid = true;
                }
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException or IOException or UnauthorizedAccessException)
            {
                _projectPathIsValid = false;
            }
        }

        _pendingAction = AiConnectionAction.None;
        Render();
        return _projectPathIsValid;
    }

    public void Prepare(AiConnectionAction action)
    {
        if (action == AiConnectionAction.Connect && !CanConnect()) return;
        if (action == AiConnectionAction.Repair &&
            (!ScopeIsReady() || _status.State is not (CodexConnectionState.Error or CodexConnectionState.Connected))) return;
        if (action == AiConnectionAction.Disconnect &&
            (!ScopeIsReady() || _status.State != CodexConnectionState.Connected)) return;
        _pendingAction = action;
        Render();
    }

    public async Task ConfirmAsync(bool confirmed, CancellationToken cancellationToken)
    {
        var action = _pendingAction;
        _pendingAction = AiConnectionAction.None;
        if (!confirmed || action == AiConnectionAction.None)
        {
            Render();
            return;
        }

        _status = action switch
        {
            AiConnectionAction.Connect => await ConnectAsync(cancellationToken).ConfigureAwait(false),
            AiConnectionAction.Repair => await RepairAsync(cancellationToken).ConfigureAwait(false),
            AiConnectionAction.Disconnect => await _service.DisconnectAsync(
                _scope, _scope == CodexConnectionScope.Project ? _projectPath : null, cancellationToken).ConfigureAwait(false),
            _ => _status,
        };

        _restartNotice = _status.State == CodexConnectionState.Connected
            ? "Restart Codex or refresh its MCP servers before using the newly connected tools."
            : null;
        Render();
    }

    public async Task VerifyAsync(CancellationToken cancellationToken)
    {
        _status = await _service.VerifyAsync(_executablePath, cancellationToken).ConfigureAwait(false);
        Render();
    }

    private Task<CodexConnectionStatus> ConnectAsync(CancellationToken cancellationToken) =>
        _scope == CodexConnectionScope.GlobalUser
            ? _service.ConnectGlobalAsync(_executablePath, cancellationToken)
            : _service.ConnectProjectAsync(_projectPath!, _projectPath!, _executablePath, cancellationToken);

    private async Task<CodexConnectionStatus> RepairAsync(CancellationToken cancellationToken)
    {
        var disconnected = await _service.DisconnectAsync(
            _scope, _scope == CodexConnectionScope.Project ? _projectPath : null, cancellationToken).ConfigureAwait(false);
        if (disconnected.State is CodexConnectionState.Error or CodexConnectionState.Unavailable)
        {
            return disconnected;
        }

        return await ConnectAsync(cancellationToken).ConfigureAwait(false);
    }

    private bool CanConnect() =>
        _scope == CodexConnectionScope.GlobalUser || _projectPathIsValid;

    private bool ScopeIsReady() =>
        _scope == CodexConnectionScope.GlobalUser || _projectPathIsValid;

    private void Render()
    {
        _view.Render(new(
            _status.State,
            _scope,
            _status.State.ToString(),
            _status.Message,
            _scope == CodexConnectionScope.GlobalUser,
            _projectPath,
            _projectPathIsValid,
            _pendingAction,
            BuildPreview(_pendingAction),
            CanConnect(),
            true,
            ScopeIsReady() && _status.State is CodexConnectionState.Error or CodexConnectionState.Connected,
            ScopeIsReady() && _status.State == CodexConnectionState.Connected,
            _restartNotice,
            McpToolCatalog.Names,
            _allowedRoots,
            _genericJson,
            _genericToml,
            AgentsGuidance));
    }

    private string? BuildPreview(AiConnectionAction action)
    {
        if (action == AiConnectionAction.None) return null;
        var target = _scope == CodexConnectionScope.GlobalUser
            ? "Codex user MCP configuration"
            : Path.Combine(_projectPath ?? "<select-project>", ".codex", "config.toml");
        var operation = action switch
        {
            AiConnectionAction.Connect => "Connect",
            AiConnectionAction.Repair => "Repair (remove managed entry, then reconnect)",
            AiConnectionAction.Disconnect => "Disconnect",
            _ => action.ToString(),
        };
        return $"Operation: {operation}{Environment.NewLine}" +
               $"Target: {target}{Environment.NewLine}" +
               $"Server: {CodexMcpConnectionService.ServerName}{Environment.NewLine}" +
               $"Executable: {_executablePath}{Environment.NewLine}" +
               "Arguments: mcp --stdio" + Environment.NewLine +
               $"Allowed roots: {string.Join("; ", _allowedRoots)}";
    }
}
