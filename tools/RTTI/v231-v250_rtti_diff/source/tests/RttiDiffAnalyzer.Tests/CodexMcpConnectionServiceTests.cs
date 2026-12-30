using RttiDiffAnalyzer.Cli.Integration.Codex;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class CodexMcpConnectionServiceTests
{
    [TestMethod]
    public async Task MissingCodexIsReportedWithoutWritingConfiguration()
    {
        var runner = new FakeRunner(new CodexProcessResult(false, -1, "", "not found"));
        var service = new CodexMcpConnectionService(runner, new StubHealthVerifier(true));

        var status = await service.GetStatusAsync(@"C:\Tools\RTTI Diff Explorer.exe", CancellationToken.None);

        Assert.AreEqual(CodexConnectionState.Unavailable, status.State);
        Assert.AreEqual(1, runner.Calls.Count);
        CollectionAssert.AreEqual(new[] { "mcp", "list", "--json" }, runner.Calls[0].ToArray());
    }

    [TestMethod]
    public async Task MachineReadableExactEntryIsConnectedAndGlobalConnectIsIdempotent()
    {
        var executable = @"C:\Tools\RTTI Diff Explorer.exe";
        var configured = Result(ListJson(executable));
        var runner = new FakeRunner(configured, configured);
        var service = new CodexMcpConnectionService(runner, new StubHealthVerifier(true));

        var status = await service.GetStatusAsync(executable, CancellationToken.None);
        var connected = await service.ConnectGlobalAsync(executable, CancellationToken.None);

        Assert.AreEqual(CodexConnectionState.Connected, status.State);
        Assert.AreEqual(CodexConnectionState.Connected, connected.State);
        Assert.AreEqual(2, runner.Calls.Count);
        Assert.IsTrue(runner.Calls.All(call => call.SequenceEqual(new[] { "mcp", "list", "--json" })));
    }

    [TestMethod]
    public async Task GlobalConnectPassesExecutableAsOneArgumentWithoutShellQuoting()
    {
        var executable = "C:\\Mod Tools\\RTTI \"Diff Explorer\".exe";
        var runner = new FakeRunner(Result("[]"), Result("Added"));
        var service = new CodexMcpConnectionService(runner, new StubHealthVerifier(true));

        var result = await service.ConnectGlobalAsync(executable, CancellationToken.None);

        Assert.AreEqual(CodexConnectionState.Connected, result.State);
        CollectionAssert.AreEqual(new[]
        {
            "mcp", "add", "rttiDiffExplorer", "--", executable, "mcp", "--stdio",
        }, runner.Calls[1].ToArray());
    }

    [TestMethod]
    public async Task GuiExecutableConnectionTargetsSiblingCliHost()
    {
        var gui = @"C:\Tools\Explorer\RTTIDiffExplorer.exe";
        var cli = @"C:\Tools\Explorer\RTTIDiffExplorer.Cli.exe";
        var runner = new FakeRunner(Result("[]"), Result("Added"));
        var verifier = new StubHealthVerifier(true);
        var service = new CodexMcpConnectionService(runner, verifier);

        await service.ConnectGlobalAsync(gui, CancellationToken.None);
        await service.VerifyAsync(gui, CancellationToken.None);

        CollectionAssert.AreEqual(new[]
        {
            "mcp", "add", "rttiDiffExplorer", "--", cli, "mcp", "--stdio",
        }, runner.Calls[1].ToArray());
        Assert.AreEqual(cli, verifier.Executable);
    }

    [TestMethod]
    public async Task MismatchedEntryRequiresRepairAndDisconnectIsExplicit()
    {
        var runner = new FakeRunner(Result(ListJson(@"C:\Other.exe")), Result("Removed"));
        var service = new CodexMcpConnectionService(runner, new StubHealthVerifier(true));

        var connect = await service.ConnectGlobalAsync(@"C:\Expected.exe", CancellationToken.None);
        var disconnect = await service.DisconnectAsync(CodexConnectionScope.GlobalUser, null, CancellationToken.None);

        Assert.AreEqual(CodexConnectionState.Error, connect.State);
        Assert.AreEqual(CodexConnectionState.ConfigurationRequired, disconnect.State);
        CollectionAssert.AreEqual(new[] { "mcp", "remove", "rttiDiffExplorer" }, runner.Calls[1].ToArray());
    }

    [TestMethod]
    public async Task VerifyDelegatesToHealthProbeAndDoesNotEditConfiguration()
    {
        var runner = new FakeRunner();
        var verifier = new StubHealthVerifier(true);
        var service = new CodexMcpConnectionService(runner, verifier);

        var result = await service.VerifyAsync(@"C:\Tools\Explorer.exe", CancellationToken.None);

        Assert.AreEqual(CodexConnectionState.Connected, result.State);
        Assert.AreEqual(@"C:\Tools\Explorer.exe", verifier.Executable);
        Assert.AreEqual(0, runner.Calls.Count);
    }

    [TestMethod]
    public async Task ProcessHealthVerifierReturnsFalseWhenExecutableIsMissing()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"missing-rtti-explorer-{Guid.NewGuid():N}.exe");

        var healthy = await new McpProcessHealthVerifier().VerifyAsync(missing, CancellationToken.None);

        Assert.IsFalse(healthy);
    }

    private static CodexProcessResult Result(string output) => new(true, 0, output, "");

    private static string ListJson(string executable) => System.Text.Json.JsonSerializer.Serialize(new[]
    {
        new
        {
            name = "rttiDiffExplorer",
            enabled = true,
            transport = new { type = "stdio", command = executable, args = new[] { "mcp", "--stdio" }, env = (object?)null },
        },
    });

    private sealed class FakeRunner(params CodexProcessResult[] results) : ICodexProcessRunner
    {
        private readonly Queue<CodexProcessResult> _results = new(results);
        public List<IReadOnlyList<string>> Calls { get; } = new();
        public Task<CodexProcessResult> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
        {
            Calls.Add(arguments.ToArray());
            return Task.FromResult(_results.Count == 0 ? new(true, 0, "[]", "") : _results.Dequeue());
        }
    }

    private sealed class StubHealthVerifier(bool success) : IMcpHealthVerifier
    {
        public string? Executable { get; private set; }
        public Task<bool> VerifyAsync(string executablePath, CancellationToken cancellationToken)
        {
            Executable = executablePath;
            return Task.FromResult(success);
        }
    }
}
