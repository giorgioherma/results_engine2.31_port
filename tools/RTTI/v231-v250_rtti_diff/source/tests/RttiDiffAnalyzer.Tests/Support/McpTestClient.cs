using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace RttiDiffAnalyzer.Tests.Support;

internal sealed class McpTestClient : IAsyncDisposable
{
    private readonly Process _process;
    private readonly List<string> _stdoutLines = new();
    private int _nextId;

    private McpTestClient(Process process) => _process = process;

    public IReadOnlyList<string> StdoutLines => _stdoutLines;
    public int ProcessId => _process.Id;

    public static McpTestClient Start(string applicationDll, string dataRoot)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(applicationDll)!,
        };
        start.ArgumentList.Add(applicationDll);
        start.ArgumentList.Add("mcp");
        start.ArgumentList.Add("--stdio");
        start.Environment[RttiDiffAnalyzer.Cli.Mcp.McpApplication.TestDataRootEnvironmentVariable] = dataRoot;
        var process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start MCP test process.");
        return new(process);
    }

    public async Task<JsonObject> RequestAsync(string method, JsonObject? parameters = null,
        TimeSpan? timeout = null)
    {
        var id = Interlocked.Increment(ref _nextId);
        var request = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id,
            ["method"] = method,
            ["params"] = parameters ?? new JsonObject(),
        };
        await _process.StandardInput.WriteLineAsync(request.ToJsonString());
        await _process.StandardInput.FlushAsync();
        var limit = timeout ?? TimeSpan.FromSeconds(15);
        while (true)
        {
            var line = await _process.StandardOutput.ReadLineAsync().WaitAsync(limit);
            if (line is null) throw new EndOfStreamException("MCP process closed stdout before replying.");
            _stdoutLines.Add(line);
            var response = JsonNode.Parse(line)?.AsObject()
                ?? throw new InvalidDataException("MCP stdout line is not a JSON object.");
            if (response["id"]?.GetValue<int>() == id) return response;
        }
    }

    public async Task NotifyAsync(string method, JsonObject? parameters = null)
    {
        var notification = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["method"] = method,
            ["params"] = parameters ?? new JsonObject(),
        };
        await _process.StandardInput.WriteLineAsync(notification.ToJsonString());
        await _process.StandardInput.FlushAsync();
    }

    public async Task<(int ExitCode, string StandardError)> CloseInputAndWaitAsync()
    {
        _process.StandardInput.Close();
        await _process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15));
        return (_process.ExitCode, await _process.StandardError.ReadToEndAsync());
    }

    public async ValueTask DisposeAsync()
    {
        if (!_process.HasExited)
        {
            try { _process.StandardInput.Close(); }
            catch (InvalidOperationException) { }
            try { await _process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(2)); }
            catch (TimeoutException) { _process.Kill(entireProcessTree: true); }
        }
        _process.Dispose();
    }
}
