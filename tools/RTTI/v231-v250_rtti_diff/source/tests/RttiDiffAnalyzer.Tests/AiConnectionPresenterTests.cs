using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Cli.Integration.Codex;
using RttiDiffAnalyzer.Cli.Integration.Mcp;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class AiConnectionPresenterTests
{
    [TestMethod]
    public async Task LoadIsReadOnlyAndRendersDetectedStatesWithGlobalRecommended()
    {
        var service = new FakeConnectionService
        {
            Status = new(CodexConnectionState.ConfigurationRequired, CodexConnectionScope.GlobalUser, "Not connected"),
        };
        var view = new RecordingView();
        var presenter = Presenter(service, view);

        await presenter.LoadAsync(CancellationToken.None);

        Assert.AreEqual(CodexConnectionState.ConfigurationRequired, view.State!.ConnectionState);
        Assert.AreEqual(CodexConnectionScope.GlobalUser, view.State.Scope);
        Assert.IsTrue(view.State.IsGlobalRecommended);
        Assert.AreEqual(1, service.StatusCalls);
        Assert.AreEqual(0, service.MutationCalls);
        Assert.AreEqual(15, view.State.Tools.Count);
        CollectionAssert.Contains(view.State.Tools.ToArray(), "list_allowed_folders");
        CollectionAssert.Contains(view.State.Tools.ToArray(), "get_source_fragments");
        CollectionAssert.AreEqual(new[] { @"C:\Dumps", @"C:\Reports" }, view.State.AllowedRoots.ToArray());
    }

    [TestMethod]
    public async Task PreviewShowsExactTargetAndCancelNeverMutatesConfiguration()
    {
        var service = new FakeConnectionService();
        var view = new RecordingView();
        var presenter = Presenter(service, view);

        presenter.Prepare(AiConnectionAction.Connect);

        Assert.AreEqual(AiConnectionAction.Connect, view.State!.PendingAction);
        StringAssert.Contains(view.State.Preview!, "rttiDiffExplorer");
        StringAssert.Contains(view.State.Preview!, @"C:\Tools\RTTIDiffExplorer.Cli.exe");
        StringAssert.Contains(view.State.Preview!, "mcp --stdio");

        await presenter.ConfirmAsync(false, CancellationToken.None);

        Assert.AreEqual(0, service.MutationCalls);
        Assert.AreEqual(AiConnectionAction.None, view.State.PendingAction);
    }

    [TestMethod]
    public async Task ConfirmedConnectVerifyRepairAndDisconnectUseExplicitServiceOperations()
    {
        var service = new FakeConnectionService();
        var view = new RecordingView();
        var presenter = Presenter(service, view);

        presenter.Prepare(AiConnectionAction.Connect);
        await presenter.ConfirmAsync(true, CancellationToken.None);
        StringAssert.Contains(view.State!.RestartNotice!, "Restart");
        await presenter.VerifyAsync(CancellationToken.None);
        presenter.Prepare(AiConnectionAction.Repair);
        await presenter.ConfirmAsync(true, CancellationToken.None);
        presenter.Prepare(AiConnectionAction.Disconnect);
        await presenter.ConfirmAsync(true, CancellationToken.None);

        CollectionAssert.AreEqual(
            new[] { "connect-global", "verify", "disconnect-global", "connect-global", "disconnect-global" },
            service.Calls.ToArray());
    }

    [TestMethod]
    public async Task ProjectScopeRequiresExistingProjectAndUsesManagedProjectTarget()
    {
        using var project = new TemporaryDirectory();
        var service = new FakeConnectionService();
        var view = new RecordingView();
        var presenter = Presenter(service, view);
        await presenter.LoadAsync(CancellationToken.None);
        presenter.SetScope(CodexConnectionScope.Project);

        Assert.IsFalse(presenter.SetProjectPath(Path.Combine(project.Path, "missing")));
        Assert.IsFalse(view.State!.CanConnect);
        Assert.IsFalse(view.State.CanRepair);
        Assert.IsFalse(view.State.CanDisconnect);
        presenter.Prepare(AiConnectionAction.Repair);
        Assert.AreEqual(AiConnectionAction.None, view.State.PendingAction);
        Assert.IsTrue(presenter.SetProjectPath(project.Path));

        presenter.Prepare(AiConnectionAction.Connect);
        StringAssert.Contains(view.State.Preview!, Path.Combine(project.Path, ".codex", "config.toml"));
        await presenter.ConfirmAsync(true, CancellationToken.None);

        CollectionAssert.Contains(service.Calls, "connect-project");
        Assert.AreEqual(project.Path, service.ProjectPath);
    }

    [TestMethod]
    public void GenericExportsAndAgentsSnippetArePortableAndContainNoSecretsOrAbsolutePaths()
    {
        var view = new RecordingView();
        _ = Presenter(new FakeConnectionService(), view);

        StringAssert.Contains(view.State!.GenericJson, "mcpServers");
        StringAssert.Contains(view.State.GenericToml, "mcp_servers.rttiDiffExplorer");
        StringAssert.Contains(view.State.AgentsSnippet, "get_server_status");
        Assert.IsFalse(view.State.AgentsSnippet.Contains(@"C:\", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(view.State.AgentsSnippet.Contains("token", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(view.State.AgentsSnippet.Contains("secret", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void AllowedFoldersUpdateImmediatelyAndAgentGuidanceKeepsPermissionUserControlled()
    {
        var view = new RecordingView();
        var presenter = Presenter(new FakeConnectionService(), view);

        presenter.UpdateAllowedRoots([@"C:\Dumps", @"C:\Reports", @"D:\Modding\RTTI"]);

        CollectionAssert.AreEqual(new[] { @"C:\Dumps", @"C:\Reports", @"D:\Modding\RTTI" },
            view.State!.AllowedRoots.ToArray());
        StringAssert.Contains(view.State.AgentsSnippet, "list_allowed_folders");
        StringAssert.Contains(view.State.AgentsSnippet, "Settings > Add allowed folder");
        StringAssert.Contains(view.State.AgentsSnippet, "cannot grant itself access");
        Assert.IsFalse(view.State.GenericJson.Contains("automatic setup", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(view.State.GenericToml.Contains("automatic setup", StringComparison.OrdinalIgnoreCase));
    }

    private static AiConnectionPresenter Presenter(FakeConnectionService service, RecordingView view) =>
        new(service, new GenericMcpConfigurationWriter(), view,
            @"C:\Tools\RTTIDiffExplorer.exe", [@"C:\Dumps", @"C:\Reports"]);

    private sealed class RecordingView : IAiConnectionView
    {
        public AiConnectionViewState? State { get; private set; }
        public void Render(AiConnectionViewState state) => State = state;
    }

    private sealed class FakeConnectionService : ICodexMcpConnectionService
    {
        public CodexConnectionStatus Status { get; set; } =
            new(CodexConnectionState.Connected, CodexConnectionScope.GlobalUser, "Connected");
        public int StatusCalls { get; private set; }
        public int MutationCalls { get; private set; }
        public List<string> Calls { get; } = new();
        public string? ProjectPath { get; private set; }

        public Task<CodexConnectionStatus> GetStatusAsync(string executablePath, CancellationToken cancellationToken)
        {
            StatusCalls++;
            return Task.FromResult(Status);
        }

        public Task<CodexConnectionStatus> ConnectGlobalAsync(string executablePath, CancellationToken cancellationToken)
        {
            MutationCalls++;
            Calls.Add("connect-global");
            return Task.FromResult(Status with { State = CodexConnectionState.Connected });
        }

        public Task<CodexConnectionStatus> ConnectProjectAsync(string projectPath, string trustedRoot,
            string executablePath, CancellationToken cancellationToken)
        {
            MutationCalls++;
            Calls.Add("connect-project");
            ProjectPath = projectPath;
            return Task.FromResult(new CodexConnectionStatus(
                CodexConnectionState.Connected, CodexConnectionScope.Project, "Connected"));
        }

        public Task<CodexConnectionStatus> DisconnectAsync(CodexConnectionScope scope, string? projectPath,
            CancellationToken cancellationToken)
        {
            MutationCalls++;
            Calls.Add(scope == CodexConnectionScope.GlobalUser ? "disconnect-global" : "disconnect-project");
            return Task.FromResult(new CodexConnectionStatus(
                CodexConnectionState.ConfigurationRequired, scope, "Disconnected"));
        }

        public Task<CodexConnectionStatus> VerifyAsync(string executablePath, CancellationToken cancellationToken)
        {
            Calls.Add("verify");
            return Task.FromResult(Status with { State = CodexConnectionState.Connected });
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-ai-page-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }
        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
