namespace RttiDiffAnalyzer.Cli.Gui;

public sealed record GuiRecentSource(string Path, string? DeclaredLabel);

public sealed record GuiSettings
{
    public const int CurrentSchemaVersion = 3;
    public const int MaximumRecentSources = 10;

    public static GuiSettings Default { get; } = new();

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public IReadOnlyList<GuiRecentSource> RecentSources { get; init; } = Array.Empty<GuiRecentSource>();

    public IReadOnlyList<string> AdditionalAllowedRoots { get; init; } = Array.Empty<string>();

    public string? CustomDumpsRoot { get; init; }

    public string? LastOutputParent { get; init; }

    public CliReportFormat Format { get; init; } = CliReportFormat.All;

    public bool OpenAfterRun { get; init; }

    public GuiSettings WithRecentSource(string path, string? declaredLabel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = System.IO.Path.GetFullPath(path);
        var recent = new List<GuiRecentSource>(MaximumRecentSources)
        {
            new(fullPath, string.IsNullOrWhiteSpace(declaredLabel) ? null : declaredLabel.Trim()),
        };
        recent.AddRange(RecentSources
            .Where(source => !string.Equals(source.Path, fullPath, StringComparison.OrdinalIgnoreCase))
            .Take(MaximumRecentSources - 1));
        return this with { RecentSources = recent };
    }

    internal GuiSettings Normalize()
    {
        var normalized = this with { RecentSources = Array.Empty<GuiRecentSource>() };
        foreach (var source in (RecentSources ?? Array.Empty<GuiRecentSource>()).Reverse())
        {
            if (source is null || string.IsNullOrWhiteSpace(source.Path)) continue;
            try
            {
                normalized = normalized.WithRecentSource(source.Path, source.DeclaredLabel);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                // Invalid stale recent entries are ignored; users can browse them again.
            }
        }
        var roots = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in AdditionalAllowedRoots ?? Array.Empty<string>())
        {
            if (string.IsNullOrWhiteSpace(root)) continue;
            try
            {
                var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root.Trim()));
                if (seen.Add(fullPath)) roots.Add(fullPath);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                // Invalid stored permissions are ignored rather than granting an unintended root.
            }
        }

        string? customDumpsRoot = null;
        if (!string.IsNullOrWhiteSpace(CustomDumpsRoot))
        {
            try
            {
                customDumpsRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(CustomDumpsRoot.Trim()));
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
            {
                // Invalid stored workspace paths are ignored; LoadAsync reports the actionable warning.
            }
        }

        return normalized with
        {
            SchemaVersion = CurrentSchemaVersion,
            AdditionalAllowedRoots = roots,
            CustomDumpsRoot = customDumpsRoot,
        };
    }
}
