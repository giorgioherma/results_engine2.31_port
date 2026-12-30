using RttiDiffAnalyzer.Cli.Gui.Pages;
using System.IO;
using RttiDiffAnalyzer.Cli.Integration.Codex;
using RttiDiffAnalyzer.Cli.Integration.Mcp;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;

namespace RttiDiffExplorer.Wpf.Tests;

[TestClass]
public sealed class AiConnectionViewModelTests
{
    [TestMethod]
    public async Task InventoryComesFromCanonicalCatalogAndIncludesAllFifteenTools()
    {
        var viewModel = NewViewModel();
        await viewModel.LoadAsync(CancellationToken.None);

        CollectionAssert.AreEqual(McpToolCatalog.Names.ToArray(), viewModel.Tools.ToArray());
        Assert.AreEqual(15, viewModel.Tools.Count);
        CollectionAssert.Contains(viewModel.Tools.ToArray(), "list_allowed_folders");
        CollectionAssert.Contains(viewModel.Tools.ToArray(), "get_source_fragments");
        CollectionAssert.Contains(viewModel.Tools.ToArray(), "list_affected_owners");
    }

    [TestMethod]
    public async Task ProjectScopeRequiresValidPathAndCancelNeverMutatesConfiguration()
    {
        var service = new RecordingConnectionService();
        var interaction = new RecordingAiInteraction { ProjectPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "missing") };
        var viewModel = NewViewModel(service, interaction);
        await viewModel.LoadAsync(CancellationToken.None);

        viewModel.Scope = CodexConnectionScope.Project;
        await viewModel.BrowseProjectCommand.ExecuteAsync(null);
        Assert.IsFalse(viewModel.CanConnect);
        await viewModel.PrepareConnectCommand.ExecuteAsync(null);
        Assert.IsFalse(viewModel.ShowConfirmation);

        viewModel.Scope = CodexConnectionScope.GlobalUser;
        await viewModel.PrepareConnectCommand.ExecuteAsync(null);
        Assert.IsTrue(viewModel.ShowConfirmation);
        StringAssert.Contains(viewModel.Preview!, "Codex user MCP configuration");
        await viewModel.CancelConfirmationCommand.ExecuteAsync(null);
        Assert.AreEqual(0, service.Mutations);
    }

    [TestMethod]
    public async Task ConfirmVerifyRepairAndDisconnectUseExplicitCommands()
    {
        var service = new RecordingConnectionService();
        var viewModel = NewViewModel(service);
        await viewModel.LoadAsync(CancellationToken.None);

        await viewModel.PrepareConnectCommand.ExecuteAsync(null);
        await viewModel.ConfirmCommand.ExecuteAsync(null);
        await viewModel.VerifyCommand.ExecuteAsync(null);
        await viewModel.PrepareRepairCommand.ExecuteAsync(null);
        await viewModel.ConfirmCommand.ExecuteAsync(null);
        await viewModel.PrepareDisconnectCommand.ExecuteAsync(null);
        await viewModel.ConfirmCommand.ExecuteAsync(null);

        CollectionAssert.AreEqual(new[] { "connect", "verify", "disconnect", "connect", "disconnect" }, service.Calls.ToArray());
    }

    [TestMethod]
    public async Task LongAllowedRootsAreRedactedForDisplayButRemainExplicitlyCopyable()
    {
        var interaction = new RecordingAiInteraction();
        var root = @"C:\Users\Private Person\Documents\Projects\Cyberpunk\Very Long Private Workspace\Dumps";
        var viewModel = NewViewModel(interaction: interaction, roots: [root]);
        await viewModel.LoadAsync(CancellationToken.None);

        Assert.IsFalse(viewModel.AllowedRoots.Single().DisplayPath.Contains("Private Person", StringComparison.Ordinal));
        await viewModel.CopyAllowedRootCommand.ExecuteAsync(viewModel.AllowedRoots.Single());
        Assert.AreEqual(root, interaction.Copied.Single());
        Assert.IsTrue(viewModel.GenericJson.Length > 20);
        Assert.IsTrue(viewModel.GenericToml.Length > 20);
        Assert.IsFalse(viewModel.AgentsSnippet.Contains(root, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void UpdateAllowedRootsRefreshesVisibleRedactedFoldersWithoutReloadingConnectionState()
    {
        var viewModel = NewViewModel();

        viewModel.UpdateAllowedRoots([@"C:\Dumps", @"C:\Reports", @"D:\Private Workspace\RTTI"]);

        Assert.AreEqual(3, viewModel.AllowedRoots.Count);
        Assert.AreEqual(@"D:\Private Workspace\RTTI", viewModel.AllowedRoots[2].FullPath);
        Assert.AreNotEqual(viewModel.AllowedRoots[2].FullPath, viewModel.AllowedRoots[2].DisplayPath);
    }

    private static AiConnectionViewModel NewViewModel(
        RecordingConnectionService? service = null,
        RecordingAiInteraction? interaction = null,
        IReadOnlyList<string>? roots = null) => new(
            service ?? new RecordingConnectionService(),
            new GenericMcpConfigurationWriter(),
            interaction ?? new RecordingAiInteraction(),
            @"C:\Tools\RTTI Diff Explorer.exe",
            roots ?? [@"C:\Dumps", @"C:\Reports"]);

    private sealed class RecordingAiInteraction : IAiConnectionInteractionService
    {
        public string? ProjectPath { get; init; }
        public List<string> Copied { get; } = [];
        public string? ChooseProjectDirectory() => ProjectPath;
        public void CopyText(string text) => Copied.Add(text);
    }

    private sealed class RecordingConnectionService : ICodexMcpConnectionService
    {
        public List<string> Calls { get; } = [];
        public int Mutations { get; private set; }
        public Task<CodexConnectionStatus> GetStatusAsync(string executablePath, CancellationToken cancellationToken) =>
            Task.FromResult(new CodexConnectionStatus(CodexConnectionState.ConfigurationRequired, CodexConnectionScope.GlobalUser, "Ready"));
        public Task<CodexConnectionStatus> ConnectGlobalAsync(string executablePath, CancellationToken cancellationToken) { Mutations++; Calls.Add("connect"); return Connected(); }
        public Task<CodexConnectionStatus> ConnectProjectAsync(string projectPath, string trustedRoot, string executablePath, CancellationToken cancellationToken) { Mutations++; Calls.Add("connect-project"); return Connected(); }
        public Task<CodexConnectionStatus> DisconnectAsync(CodexConnectionScope scope, string? projectPath, CancellationToken cancellationToken) { Mutations++; Calls.Add("disconnect"); return Task.FromResult(new CodexConnectionStatus(CodexConnectionState.ConfigurationRequired, scope, "Disconnected")); }
        public Task<CodexConnectionStatus> VerifyAsync(string executablePath, CancellationToken cancellationToken) { Calls.Add("verify"); return Connected(); }
        private static Task<CodexConnectionStatus> Connected() => Task.FromResult(new CodexConnectionStatus(CodexConnectionState.Connected, CodexConnectionScope.GlobalUser, "Connected"));
    }
}
