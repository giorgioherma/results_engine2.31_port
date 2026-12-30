using System.Diagnostics;
using System.Text.Json;
using RttiDiffAnalyzer.Cli.Integration.Mcp;

namespace RttiDiffAnalyzer.Cli.Integration.Codex;

public enum CodexConnectionState
{
    Unavailable,
    ConfigurationRequired,
    Connected,
    Error,
}

public enum CodexConnectionScope
{
    GlobalUser,
    Project,
}

public sealed record CodexConnectionStatus(
    CodexConnectionState State,
    CodexConnectionScope Scope,
    string Message,
    string? ConfigPath = null);

public interface IMcpHealthVerifier
{
    Task<bool> VerifyAsync(string executablePath, CancellationToken cancellationToken);
}

public interface ICodexMcpConnectionService
{
    Task<CodexConnectionStatus> GetStatusAsync(string executablePath, CancellationToken cancellationToken);
    Task<CodexConnectionStatus> ConnectGlobalAsync(string executablePath, CancellationToken cancellationToken);
    Task<CodexConnectionStatus> ConnectProjectAsync(
        string projectPath, string trustedRoot, string executablePath, CancellationToken cancellationToken);
    Task<CodexConnectionStatus> DisconnectAsync(
        CodexConnectionScope scope, string? projectPath, CancellationToken cancellationToken);
    Task<CodexConnectionStatus> VerifyAsync(string executablePath, CancellationToken cancellationToken);
}

public sealed class CodexMcpConnectionService : ICodexMcpConnectionService
{
    public const string ServerName = "rttiDiffExplorer";

    private static readonly string[] ListArguments = ["mcp", "list", "--json"];
    private readonly ICodexProcessRunner _runner;
    private readonly IMcpHealthVerifier _healthVerifier;
    private readonly ProjectCodexConfigEditor _projectEditor;

    public CodexMcpConnectionService(
        ICodexProcessRunner runner,
        IMcpHealthVerifier healthVerifier,
        ProjectCodexConfigEditor? projectEditor = null)
    {
        _runner = runner ?? throw new ArgumentNullException(nameof(runner));
        _healthVerifier = healthVerifier ?? throw new ArgumentNullException(nameof(healthVerifier));
        _projectEditor = projectEditor ?? new ProjectCodexConfigEditor();
    }

    public async Task<CodexConnectionStatus> GetStatusAsync(
        string executablePath,
        CancellationToken cancellationToken)
    {
        executablePath = McpHostExecutablePath.Resolve(executablePath);
        var result = await _runner.RunAsync(ListArguments, cancellationToken).ConfigureAwait(false);
        if (!result.Started)
        {
            return Status(CodexConnectionState.Unavailable, "Codex CLI is not installed or is not available in PATH.");
        }

        if (result.ExitCode != 0)
        {
            return Status(CodexConnectionState.Error, CleanError(result, "Unable to read Codex MCP configuration."));
        }

        try
        {
            using var document = JsonDocument.Parse(result.StandardOutput);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return Status(CodexConnectionState.Error, "Codex returned an unexpected MCP configuration format.");
            }

            JsonElement? entry = null;
            foreach (var item in document.RootElement.EnumerateArray())
            {
                if (item.TryGetProperty("name", out var name) && name.GetString() == ServerName)
                {
                    entry = item;
                    break;
                }
            }

            if (entry is null)
            {
                return Status(CodexConnectionState.ConfigurationRequired, "RTTI Diff Explorer is not connected to Codex.");
            }

            return EntryMatches(entry.Value, executablePath)
                ? Status(CodexConnectionState.Connected, "Codex is connected to this RTTI Diff Explorer executable.")
                : Status(CodexConnectionState.Error, "A different or invalid rttiDiffExplorer entry already exists.");
        }
        catch (JsonException exception)
        {
            return Status(CodexConnectionState.Error, $"Codex returned invalid JSON: {exception.Message}");
        }
    }

    public async Task<CodexConnectionStatus> ConnectGlobalAsync(
        string executablePath,
        CancellationToken cancellationToken)
    {
        executablePath = McpHostExecutablePath.Resolve(executablePath);
        var status = await GetStatusAsync(executablePath, cancellationToken).ConfigureAwait(false);
        if (status.State is CodexConnectionState.Connected or CodexConnectionState.Unavailable or CodexConnectionState.Error)
        {
            return status;
        }

        var arguments = new[]
        {
            "mcp", "add", ServerName, "--", executablePath, "mcp", "--stdio",
        };
        var result = await _runner.RunAsync(arguments, cancellationToken).ConfigureAwait(false);
        if (!result.Started)
        {
            return Status(CodexConnectionState.Unavailable, "Codex CLI is not installed or is not available in PATH.");
        }

        return result.ExitCode == 0
            ? Status(CodexConnectionState.Connected, "RTTI Diff Explorer was connected to Codex for the current user.")
            : Status(CodexConnectionState.Error, CleanError(result, "Codex rejected the MCP connection."));
    }

    public async Task<CodexConnectionStatus> ConnectProjectAsync(
        string projectPath,
        string trustedRoot,
        string executablePath,
        CancellationToken cancellationToken)
    {
        executablePath = McpHostExecutablePath.Resolve(executablePath);
        try
        {
            var result = await _projectEditor.ConnectAsync(
                projectPath, trustedRoot, executablePath, cancellationToken).ConfigureAwait(false);
            return new(
                CodexConnectionState.Connected,
                CodexConnectionScope.Project,
                result.Changed ? "The project MCP connection was written." : "The project MCP connection is already current.",
                result.ConfigPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
        {
            return new(CodexConnectionState.Error, CodexConnectionScope.Project, exception.Message);
        }
    }

    public async Task<CodexConnectionStatus> DisconnectAsync(
        CodexConnectionScope scope,
        string? projectPath,
        CancellationToken cancellationToken)
    {
        if (scope == CodexConnectionScope.Project)
        {
            if (string.IsNullOrWhiteSpace(projectPath))
            {
                return new(CodexConnectionState.Error, scope, "A project path is required.");
            }

            try
            {
                var result = await _projectEditor.DisconnectAsync(
                    projectPath, projectPath, cancellationToken).ConfigureAwait(false);
                return new(
                    CodexConnectionState.ConfigurationRequired,
                    scope,
                    result.Changed ? "The project MCP connection was removed." : "No managed project connection was present.",
                    result.ConfigPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException)
            {
                return new(CodexConnectionState.Error, scope, exception.Message);
            }
        }

        var command = await _runner.RunAsync(
            ["mcp", "remove", ServerName], cancellationToken).ConfigureAwait(false);
        if (!command.Started)
        {
            return Status(CodexConnectionState.Unavailable, "Codex CLI is not installed or is not available in PATH.");
        }

        return command.ExitCode == 0
            ? Status(CodexConnectionState.ConfigurationRequired, "The global Codex MCP connection was removed.")
            : Status(CodexConnectionState.Error, CleanError(command, "Codex could not remove the MCP connection."));
    }

    public async Task<CodexConnectionStatus> VerifyAsync(
        string executablePath,
        CancellationToken cancellationToken)
    {
        executablePath = McpHostExecutablePath.Resolve(executablePath);
        var healthy = await _healthVerifier.VerifyAsync(executablePath, cancellationToken).ConfigureAwait(false);
        return healthy
            ? Status(CodexConnectionState.Connected, "The MCP server completed an isolated stdio health check.")
            : Status(CodexConnectionState.Error, "The MCP server did not complete its isolated stdio health check.");
    }

    private static bool EntryMatches(JsonElement entry, string executablePath)
    {
        if (entry.TryGetProperty("enabled", out var enabled) && enabled.ValueKind == JsonValueKind.False)
        {
            return false;
        }

        if (!entry.TryGetProperty("transport", out var transport) ||
            !transport.TryGetProperty("type", out var type) || type.GetString() != "stdio" ||
            !transport.TryGetProperty("command", out var command) ||
            !string.Equals(command.GetString(), executablePath, StringComparison.OrdinalIgnoreCase) ||
            !transport.TryGetProperty("args", out var args) || args.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        var values = args.EnumerateArray().Select(value => value.GetString()).ToArray();
        return values.SequenceEqual(new[] { "mcp", "--stdio" });
    }

    private static CodexConnectionStatus Status(CodexConnectionState state, string message) =>
        new(state, CodexConnectionScope.GlobalUser, message);

    private static string CleanError(CodexProcessResult result, string fallback)
    {
        var detail = string.IsNullOrWhiteSpace(result.StandardError)
            ? result.StandardOutput
            : result.StandardError;
        return string.IsNullOrWhiteSpace(detail) ? fallback : detail.Trim();
    }
}

public sealed class McpProcessHealthVerifier : IMcpHealthVerifier
{
    public async Task<bool> VerifyAsync(string executablePath, CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add("mcp");
        startInfo.ArgumentList.Add("--stdio");

        using var process = new Process { StartInfo = startInfo };
        var started = false;
        try
        {
            if (!process.Start()) return false;
            started = true;
            await process.StandardInput.WriteLineAsync(
                "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-06-18\",\"capabilities\":{},\"clientInfo\":{\"name\":\"rtti-diff-explorer-health\",\"version\":\"1\"}}}")
                .ConfigureAwait(false);
            await process.StandardInput.FlushAsync(cancellationToken).ConfigureAwait(false);

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            var response = await process.StandardOutput.ReadLineAsync(timeout.Token).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(response)) return false;

            using var document = JsonDocument.Parse(response);
            return document.RootElement.TryGetProperty("id", out var id) && id.GetInt32() == 1 &&
                   document.RootElement.TryGetProperty("result", out _);
        }
        catch (Exception exception) when (exception is IOException or JsonException or System.ComponentModel.Win32Exception or OperationCanceledException)
        {
            return false;
        }
        finally
        {
            if (started && !process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
    }
}
