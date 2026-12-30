using System.Text.RegularExpressions;
using RttiDiffAnalyzer.Cli.Integration.Mcp;

namespace RttiDiffAnalyzer.Cli.Integration.Codex;

public sealed record ProjectConfigEditResult(bool Changed, string ConfigPath, string? BackupPath);

public sealed partial class ProjectCodexConfigEditor
{
    public const string ManagedBlockStart = "# BEGIN RTTI DIFF EXPLORER MANAGED MCP";
    public const string ManagedBlockEnd = "# END RTTI DIFF EXPLORER MANAGED MCP";

    private readonly Func<DateTimeOffset> _clock;

    public ProjectCodexConfigEditor(Func<DateTimeOffset>? clock = null)
    {
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public async Task<ProjectConfigEditResult> ConnectAsync(
        string projectPath,
        string trustedRoot,
        string executablePath,
        CancellationToken cancellationToken)
    {
        var project = ValidateProject(projectPath, trustedRoot);
        var configPath = Path.Combine(project, ".codex", "config.toml");
        var current = File.Exists(configPath)
            ? await File.ReadAllTextAsync(configPath, cancellationToken).ConfigureAwait(false)
            : string.Empty;
        var block = CreateManagedBlock(executablePath);
        var range = FindManagedRange(current);

        string updated;
        if (range is not null)
        {
            var existing = current[range.Value.Start..range.Value.End];
            if (string.Equals(existing, block, StringComparison.Ordinal))
            {
                return new(false, configPath, null);
            }

            updated = current[..range.Value.Start] + block + current[range.Value.End..];
        }
        else
        {
            if (UnmanagedServerTable().IsMatch(current))
            {
                throw new InvalidOperationException(
                    "An unmanaged rttiDiffExplorer MCP entry already exists. Remove or rename it before connecting.");
            }

            var separator = current.Length == 0 || current.EndsWith('\n') ? string.Empty : Environment.NewLine;
            var gap = current.Length == 0 ? string.Empty : Environment.NewLine;
            updated = current + separator + gap + block;
        }

        return await WriteAtomicAsync(configPath, current, updated, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ProjectConfigEditResult> DisconnectAsync(
        string projectPath,
        string trustedRoot,
        CancellationToken cancellationToken)
    {
        var project = ValidateProject(projectPath, trustedRoot);
        var configPath = Path.Combine(project, ".codex", "config.toml");
        if (!File.Exists(configPath))
        {
            return new(false, configPath, null);
        }

        var current = await File.ReadAllTextAsync(configPath, cancellationToken).ConfigureAwait(false);
        var range = FindManagedRange(current);
        if (range is null)
        {
            return new(false, configPath, null);
        }

        var updated = current.Remove(range.Value.Start, range.Value.End - range.Value.Start);
        while (updated.Contains(Environment.NewLine + Environment.NewLine + Environment.NewLine, StringComparison.Ordinal))
        {
            updated = updated.Replace(
                Environment.NewLine + Environment.NewLine + Environment.NewLine,
                Environment.NewLine + Environment.NewLine,
                StringComparison.Ordinal);
        }

        return await WriteAtomicAsync(configPath, current, updated, cancellationToken).ConfigureAwait(false);
    }

    public string Preview(string executablePath) => CreateManagedBlock(executablePath);

    private static string CreateManagedBlock(string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        if (!Path.IsPathFullyQualified(executablePath))
        {
            throw new ArgumentException("The executable path must be absolute.", nameof(executablePath));
        }

        return $"{ManagedBlockStart}{Environment.NewLine}" +
               "[mcp_servers.rttiDiffExplorer]" + Environment.NewLine +
               $"command = \"{GenericMcpConfigurationWriter.EscapeToml(executablePath)}\"{Environment.NewLine}" +
               "args = [\"mcp\", \"--stdio\"]" + Environment.NewLine +
               $"{ManagedBlockEnd}{Environment.NewLine}";
    }

    private static string ValidateProject(string projectPath, string trustedRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(trustedRoot);

        var project = Path.GetFullPath(projectPath).TrimEnd(Path.DirectorySeparatorChar);
        var root = Path.GetFullPath(trustedRoot).TrimEnd(Path.DirectorySeparatorChar);
        if (!Directory.Exists(project))
        {
            throw new DirectoryNotFoundException(project);
        }

        var relative = Path.GetRelativePath(root, project);
        if (Path.IsPathRooted(relative) || relative == ".." ||
            relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new UnauthorizedAccessException("The project is outside the trusted root.");
        }

        for (var current = project; ; current = Path.GetDirectoryName(current)!)
        {
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
            {
                throw new UnauthorizedAccessException("Reparse points are not allowed in the project path.");
            }

            if (string.Equals(current, root, StringComparison.OrdinalIgnoreCase))
            {
                break;
            }
        }

        return project;
    }

    private async Task<ProjectConfigEditResult> WriteAtomicAsync(
        string configPath,
        string current,
        string updated,
        CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(configPath)!;
        Directory.CreateDirectory(directory);

        string? backupPath = null;
        if (File.Exists(configPath))
        {
            var backupBase = Path.Combine(directory, $"config.toml.backup-{_clock():yyyyMMddTHHmmssZ}");
            backupPath = backupBase;
            for (var suffix = 1; File.Exists(backupPath); suffix++)
            {
                backupPath = $"{backupBase}-{suffix}";
            }
            File.Copy(configPath, backupPath, overwrite: false);
        }

        var temporaryPath = Path.Combine(directory, $".config.toml.{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllTextAsync(temporaryPath, updated, cancellationToken).ConfigureAwait(false);
            File.Move(temporaryPath, configPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }

        return new(true, configPath, backupPath);
    }

    private static (int Start, int End)? FindManagedRange(string text)
    {
        var start = text.IndexOf(ManagedBlockStart, StringComparison.Ordinal);
        if (start < 0)
        {
            return null;
        }

        var endMarker = text.IndexOf(ManagedBlockEnd, start, StringComparison.Ordinal);
        if (endMarker < 0)
        {
            throw new InvalidOperationException("The managed Codex MCP block is incomplete.");
        }

        var end = endMarker + ManagedBlockEnd.Length;
        if (end < text.Length && text[end] == '\r') end++;
        if (end < text.Length && text[end] == '\n') end++;
        return (start, end);
    }

    [GeneratedRegex(@"(?m)^\s*\[mcp_servers\.rttiDiffExplorer\]\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex UnmanagedServerTable();
}
