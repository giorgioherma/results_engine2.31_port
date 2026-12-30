using RttiDiffAnalyzer.Cli.Gui;

namespace RttiDiffAnalyzer.Cli.Mcp;

public sealed class McpRegistryRefreshGate
{
    private static readonly StringComparer PathComparer = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    private readonly ApplicationPaths _paths;
    private readonly McpRegistryService _registry;
    private readonly GuiSettingsStore _settingsStore;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private string[] _allowedRoots;

    public McpRegistryRefreshGate(ApplicationPaths paths, GuiSettings initialSettings,
        McpRegistryService registry, GuiSettingsStore? settingsStore = null)
    {
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _settingsStore = settingsStore ?? new GuiSettingsStore();
        _allowedRoots = Normalize(initialSettings ?? throw new ArgumentNullException(nameof(initialSettings)));
    }

    public async Task EnsureCurrentAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var loaded = await _settingsStore.LoadAsync(_paths.Settings, cancellationToken, upgradeSchema: false)
                .ConfigureAwait(false);
            var roots = Normalize(loaded.Settings);
            if (_allowedRoots.SequenceEqual(roots, PathComparer)) return;
            await _registry.ReloadAsync(_paths, loaded.Settings, cancellationToken).ConfigureAwait(false);
            _allowedRoots = roots;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static string[] Normalize(GuiSettings settings) =>
        (settings.AdditionalAllowedRoots ?? Array.Empty<string>())
        .Where(path => !string.IsNullOrWhiteSpace(path))
        .Select(path => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim())))
        .Distinct(PathComparer)
        .OrderBy(path => path, PathComparer)
        .ToArray();
}
