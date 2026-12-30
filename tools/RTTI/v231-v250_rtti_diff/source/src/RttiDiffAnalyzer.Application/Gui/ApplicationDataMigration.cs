namespace RttiDiffAnalyzer.Cli.Gui;

public sealed record DataMigrationResult(ApplicationPaths Paths, string? Warning);

public sealed class ApplicationDataMigration
{
    private enum DirectoryProbeResult { Empty, HasEntries, Failed }

    private readonly IApplicationFileSystem _fileSystem;

    public ApplicationDataMigration(IApplicationFileSystem? fileSystem = null)
    {
        _fileSystem = fileSystem ?? new ApplicationFileSystem();
    }

    public async Task<DataMigrationResult> MigrateAsync(ApplicationPaths paths, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(paths);
        cancellationToken.ThrowIfCancellationRequested();
        var warnings = new List<string>();
        var activePaths = paths;

        // Select locations only. Never move, merge, delete, or copy user dump/report trees.
        var dumpsProbe = paths.LegacyDumps is null
            ? DirectoryProbeResult.Empty
            : ProbeDirectory(paths.LegacyDumps, warnings);
        var reportsProbe = paths.LegacyReports is null
            ? DirectoryProbeResult.Empty
            : ProbeDirectory(paths.LegacyReports, warnings);
        var legacyProbeFailed = dumpsProbe == DirectoryProbeResult.Failed ||
                                reportsProbe == DirectoryProbeResult.Failed;
        var hasLegacyData = paths.LegacyDataRoot is not null && !legacyProbeFailed &&
                            (dumpsProbe == DirectoryProbeResult.HasEntries ||
                             reportsProbe == DirectoryProbeResult.HasEntries);
        if (hasLegacyData)
        {
            if (_fileSystem.DirectoryExists(paths.DataRoot))
            {
                warnings.Add($"Both data roots exist. Using '{paths.DataRoot}'; legacy data remains untouched at '{paths.LegacyDataRoot}'.");
            }
            else
            {
                activePaths = paths with
                {
                    DataRoot = paths.LegacyDataRoot!,
                    Dumps = paths.LegacyDumps!,
                    Reports = paths.LegacyReports!,
                };
                warnings.Add($"Using legacy data at '{paths.LegacyDataRoot}'. Dump and report trees have not been moved or copied.");
            }
        }

        if (paths.LegacySettings is not null && _fileSystem.FileExists(paths.LegacySettings))
        {
            if (_fileSystem.FileExists(paths.Settings))
            {
                warnings.Add($"Using current settings at '{paths.Settings}'; legacy settings remain untouched at '{paths.LegacySettings}'.");
            }
            else
            {
                var store = new GuiSettingsStore(_fileSystem);
                // The legacy file is a read-only migration source, including schema 1.
                var loaded = await store.LoadAsync(paths.LegacySettings, cancellationToken, upgradeSchema: false)
                    .ConfigureAwait(false);
                if (loaded.Warning is not null)
                {
                    warnings.Add($"Legacy settings at '{paths.LegacySettings}' were not migrated: {loaded.Warning}");
                }
                else
                {
                    try
                    {
                        // Refuse replacement even if another process creates the destination after the existence check.
                        await store.SaveAsync(paths.Settings, loaded.Settings, cancellationToken, overwrite: false)
                            .ConfigureAwait(false);
                        warnings.Add($"Settings migrated to '{paths.Settings}'; the original remains untouched at '{paths.LegacySettings}'.");
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        warnings.Add($"Unable to migrate legacy settings from '{paths.LegacySettings}' to '{paths.Settings}': {exception.Message}");
                    }
                }
            }
        }

        return new(activePaths, warnings.Count == 0 ? null : string.Join(Environment.NewLine, warnings));
    }

    private DirectoryProbeResult ProbeDirectory(string path, ICollection<string> warnings)
    {
        try
        {
            return _fileSystem.DirectoryHasEntries(path)
                ? DirectoryProbeResult.HasEntries
                : DirectoryProbeResult.Empty;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            warnings.Add($"Unable to inspect legacy data at '{path}': {exception.Message}. Using current paths.");
            return DirectoryProbeResult.Failed;
        }
    }
}
