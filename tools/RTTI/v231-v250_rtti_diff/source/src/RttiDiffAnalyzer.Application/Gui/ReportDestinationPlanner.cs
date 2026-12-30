using System.Text;

namespace RttiDiffAnalyzer.Cli.Gui;

public static class ReportDestinationPlanner
{
    public const int MaximumDirectoryNameLength = 180;
    private const int MaximumSourceComponentLength = 72;
    private static readonly object ReservationGate = new();
    private static readonly char[] WindowsInvalidCharacters = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];
    private static readonly HashSet<string> ReservedDeviceNames = BuildReservedDeviceNames();

    public static string Suggest(
        SourceCardState oldState,
        SourceCardState newState,
        string reportsRoot,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(oldState);
        ArgumentNullException.ThrowIfNull(newState);
        ArgumentException.ThrowIfNullOrWhiteSpace(reportsRoot);
        var oldName = SourceName(oldState, "old");
        var newName = SourceName(newState, "new");
        var directoryName = $"{oldName}-to-{newName}-{now:yyyyMMdd-HHmmss}";
        if (directoryName.Length > MaximumDirectoryNameLength)
        {
            directoryName = directoryName[..MaximumDirectoryNameLength].TrimEnd(' ', '.');
        }
        return Path.Combine(Path.GetFullPath(reportsRoot), directoryName);
    }

    public static string ReserveAvailablePath(string desiredPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(desiredPath);
        var fullPath = Path.GetFullPath(desiredPath);
        lock (ReservationGate)
        {
            for (var suffix = 1; ; suffix++)
            {
                var candidate = suffix == 1 ? fullPath : $"{fullPath}-{suffix}";
                if (File.Exists(candidate) || Directory.Exists(candidate)) continue;
                Directory.CreateDirectory(candidate);
                return candidate;
            }
        }
    }

    private static string SourceName(SourceCardState state, string fallback)
    {
        var label = Sanitize(state.DeclaredLabel, string.Empty);
        if (label.Length > 0) return label;
        var displayName = state.Identity?.DisplayName;
        if (!string.IsNullOrWhiteSpace(displayName)) displayName = Path.GetFileNameWithoutExtension(displayName);
        return Sanitize(displayName, fallback);
    }

    private static string Sanitize(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        var builder = new StringBuilder(value.Length);
        foreach (var character in value.Normalize())
        {
            if (character < ' ' || WindowsInvalidCharacters.Contains(character)) continue;
            builder.Append(character);
        }
        var sanitized = builder.ToString().Trim().TrimEnd(' ', '.');
        if (sanitized.Length > MaximumSourceComponentLength)
        {
            sanitized = sanitized[..MaximumSourceComponentLength].TrimEnd(' ', '.');
        }
        if (sanitized.Length == 0 || ReservedDeviceNames.Contains(sanitized)) return fallback;
        return sanitized;
    }

    private static HashSet<string> BuildReservedDeviceNames()
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "CON", "PRN", "AUX", "NUL" };
        for (var index = 1; index <= 9; index++)
        {
            names.Add($"COM{index}");
            names.Add($"LPT{index}");
        }
        return names;
    }
}
