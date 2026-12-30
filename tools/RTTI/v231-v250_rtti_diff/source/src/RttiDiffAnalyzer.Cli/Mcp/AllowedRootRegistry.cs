using RttiDiffAnalyzer.Cli.Gui;

namespace RttiDiffAnalyzer.Cli.Mcp;

public sealed record AllowedRootDescriptor(string Path, string Kind);

/// <summary>
/// Canonical filesystem boundary used by MCP services. A path must already exist,
/// remain under an explicitly allowed root, and contain no reparse-point component.
/// </summary>
public sealed class AllowedRootRegistry
{
    private static readonly StringComparison PathComparison = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

    private readonly string[] _roots;
    private readonly AllowedRootDescriptor[] _descriptors;

    private AllowedRootRegistry(IEnumerable<AllowedRootDescriptor> roots)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        _descriptors = roots
            .Select(item => new AllowedRootDescriptor(NormalizePath(item.Path), item.Kind))
            .GroupBy(item => item.Path, comparer)
            .Select(group => group.OrderBy(item => item.Kind == "BuiltIn" ? 0 : 1).First())
            .OrderBy(item => item.Path, comparer)
            .ToArray();
        _roots = _descriptors.Select(item => item.Path)
            .OrderByDescending(path => path.Length)
            .ThenBy(path => path, comparer)
            .ToArray();
    }

    public IReadOnlyList<AllowedRootDescriptor> Roots => _descriptors;

    public static AllowedRootRegistry Create(ApplicationPaths paths, GuiSettings settings)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(settings);
        var roots = new List<AllowedRootDescriptor>
        {
            new(paths.Dumps, "BuiltIn"),
            new(paths.Reports, "BuiltIn"),
        };
        roots.AddRange((settings.AdditionalAllowedRoots ?? Array.Empty<string>())
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(path => new AllowedRootDescriptor(path, "Allowed")));
        return new(roots);
    }

    public bool ContainsPath(string candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate)) return false;
        try
        {
            var canonical = NormalizePath(candidate);
            return _roots.Any(root => IsWithin(canonical, root));
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }

    public bool TryResolveExistingPath(string candidate, out string path)
    {
        path = string.Empty;
        if (string.IsNullOrWhiteSpace(candidate)) return false;
        try
        {
            var canonical = NormalizePath(candidate);
            if (!File.Exists(canonical) && !Directory.Exists(canonical)) return false;
            var root = _roots.FirstOrDefault(allowedRoot => IsWithin(canonical, allowedRoot));
            if (root is null || ContainsReparsePoint(canonical)) return false;
            path = canonical;
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or PathTooLongException
                                           or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string NormalizePath(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim()));

    private static bool IsWithin(string candidate, string root)
    {
        if (string.Equals(candidate, root, PathComparison)) return true;
        var prefix = root + Path.DirectorySeparatorChar;
        return candidate.StartsWith(prefix, PathComparison);
    }

    private static bool ContainsReparsePoint(string candidate)
    {
        for (var current = candidate; current is not null; current = Path.GetDirectoryName(current))
        {
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) return true;
        }
        return false;
    }
}
