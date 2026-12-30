namespace RttiDiffAnalyzer.Cli.Gui.Pages;

public sealed record AllowedRootViewState(string Path, bool IsManaged)
{
    public string KindLabel => IsManaged ? "Built-in folder" : "Allowed folder";
}
public sealed record SettingsViewState(
    IReadOnlyList<AllowedRootViewState> Roots,
    string EffectiveDumpsRoot,
    bool UsesDefaultDumpsRoot,
    string Message,
    string? Warning);
public interface ISettingsView { void Render(SettingsViewState state); }

public sealed class SettingsPresenter
{
    private readonly ApplicationPaths _paths;
    private readonly GuiSettingsStore _store;
    private readonly ISettingsView _view;
    private GuiSettings _settings = GuiSettings.Default;
    private string? _warning;

    public SettingsPresenter(ApplicationPaths paths, GuiSettingsStore store, ISettingsView view)
    {
        _paths = paths;
        _store = store;
        _view = view;
        Render("Settings have not been loaded.");
    }

    public GuiSettings CurrentSettings => _settings;

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        var result = await _store.LoadAsync(_paths.Settings, cancellationToken).ConfigureAwait(false);
        _settings = result.Settings;
        _warning = result.Warning;
        Render("Allowed folders grant read access to their descendants for the application and connected MCP clients.");
    }

    public async Task<bool> AddRootAsync(string root, CancellationToken cancellationToken)
    {
        var normalized = Normalize(root);
        if (normalized is null || IsManaged(normalized) || _settings.AdditionalAllowedRoots.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            return false;
        var candidate = _settings with { AdditionalAllowedRoots = _settings.AdditionalAllowedRoots.Append(normalized).ToArray() };
        await SaveAsync(candidate, "Allowed folder added. No files were moved or modified.", cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task<bool> ChangeDumpsRootAsync(string root, CancellationToken cancellationToken)
    {
        var normalized = Normalize(root);
        if (normalized is null) return false;
        var current = WorkspacePathResolver.GetDumpsRoot(_paths, _settings);
        if (string.Equals(current, normalized, StringComparison.OrdinalIgnoreCase)) return false;
        var candidate = _settings with { CustomDumpsRoot = normalized };
        await SaveAsync(candidate, "Dump library changed. Existing files were not moved or copied.", cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    public Task ResetDumpsRootAsync(CancellationToken cancellationToken)
    {
        if (_settings.CustomDumpsRoot is null) return Task.CompletedTask;
        return SaveAsync(_settings with { CustomDumpsRoot = null },
            "Default dump library restored. Existing files were not moved or copied.", cancellationToken);
    }

    public async Task<bool> RemoveRootAsync(string root, CancellationToken cancellationToken)
    {
        var normalized = Normalize(root);
        if (normalized is null || IsManaged(normalized)) return false;
        var remaining = _settings.AdditionalAllowedRoots.Where(item => !string.Equals(item, normalized, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (remaining.Length == _settings.AdditionalAllowedRoots.Count) return false;
        var candidate = _settings with { AdditionalAllowedRoots = remaining };
        await SaveAsync(candidate, "Allowed folder access removed. No files were deleted.", cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task ResetAsync(CancellationToken cancellationToken)
    {
        await SaveAsync(GuiSettings.Default, "Settings reset to defaults.", cancellationToken, clearWarning: true).ConfigureAwait(false);
    }

    private async Task SaveAsync(GuiSettings candidate, string message, CancellationToken cancellationToken,
        bool clearWarning = false)
    {
        await _store.SaveAsync(_paths.Settings, candidate, cancellationToken).ConfigureAwait(false);
        _settings = candidate;
        if (clearWarning) _warning = null;
        Render(message);
    }

    private void Render(string message)
    {
        var effectiveDumpsRoot = WorkspacePathResolver.GetDumpsRoot(_paths, _settings);
        var roots = new[]
            {
                new AllowedRootViewState(effectiveDumpsRoot, true),
                new AllowedRootViewState(Path.GetFullPath(_paths.Reports), true),
            }
            .Concat(_settings.AdditionalAllowedRoots.Select(root => new AllowedRootViewState(root, false)))
            .ToArray();
        _view.Render(new(
            roots,
            effectiveDumpsRoot,
            _settings.CustomDumpsRoot is null,
            message,
            _warning));
    }

    private bool IsManaged(string path) => string.Equals(path, WorkspacePathResolver.GetDumpsRoot(_paths, _settings), StringComparison.OrdinalIgnoreCase) ||
        string.Equals(path, Path.GetFullPath(_paths.Reports), StringComparison.OrdinalIgnoreCase);

    private static string? Normalize(string root)
    {
        if (string.IsNullOrWhiteSpace(root)) return null;
        try { return Path.TrimEndingDirectorySeparator(Path.GetFullPath(root.Trim())); }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException) { return null; }
    }
}
