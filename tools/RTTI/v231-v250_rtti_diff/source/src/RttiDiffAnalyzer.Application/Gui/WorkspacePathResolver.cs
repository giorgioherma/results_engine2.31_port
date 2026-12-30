namespace RttiDiffAnalyzer.Cli.Gui;

public static class WorkspacePathResolver
{
    public static string GetDumpsRoot(ApplicationPaths paths, GuiSettings settings)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(settings);

        var selected = string.IsNullOrWhiteSpace(settings.CustomDumpsRoot)
            ? paths.Dumps
            : settings.CustomDumpsRoot;
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(selected));
    }
}
