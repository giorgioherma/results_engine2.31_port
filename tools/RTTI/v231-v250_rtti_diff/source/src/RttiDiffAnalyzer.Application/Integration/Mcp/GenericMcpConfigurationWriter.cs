using System.Text.Json;

namespace RttiDiffAnalyzer.Cli.Integration.Mcp;

public static class McpHostExecutablePath
{
    public const string GuiFileName = "RTTIDiffExplorer.exe";
    public const string CliFileName = "RTTIDiffExplorer.Cli.exe";

    public static string Resolve(string executablePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        if (!Path.IsPathFullyQualified(executablePath))
            throw new ArgumentException("The executable path must be absolute.", nameof(executablePath));
        var fullPath = Path.GetFullPath(executablePath);
        return string.Equals(Path.GetFileName(fullPath), GuiFileName, StringComparison.OrdinalIgnoreCase)
            ? Path.Combine(Path.GetDirectoryName(fullPath)!, CliFileName)
            : fullPath;
    }
}

public sealed class GenericMcpConfigurationWriter
{
    public string CreateJson(string executablePath)
    {
        executablePath = RequireExecutable(executablePath);
        return JsonSerializer.Serialize(new
        {
            mcpServers = new Dictionary<string, object>
            {
                ["rttiDiffExplorer"] = new
                {
                    command = executablePath,
                    args = new[] { "mcp", "--stdio" },
                },
            },
        }, new JsonSerializerOptions { WriteIndented = true });
    }

    public string CreateToml(string executablePath)
    {
        executablePath = RequireExecutable(executablePath);
        return $"[mcp_servers.rttiDiffExplorer]\ncommand = \"{EscapeToml(executablePath)}\"\nargs = [\"mcp\", \"--stdio\"]\n";
    }

    public static string EscapeToml(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);

    private static string RequireExecutable(string executablePath)
        => McpHostExecutablePath.Resolve(executablePath);
}
