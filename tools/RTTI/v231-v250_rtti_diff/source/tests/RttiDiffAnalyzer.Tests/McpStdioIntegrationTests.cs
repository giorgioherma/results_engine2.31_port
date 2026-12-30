using System.Text.Json.Nodes;
using RttiDiffAnalyzer.Cli;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Tests.Support;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class McpStdioIntegrationTests
{
    [TestMethod]
    public async Task RealProcessInitializesListsInvokesJobsAndStopsAtEofWithCleanStdout()
    {
        using var fixture = new McpProcessFixture();
        fixture.CopyDump("minimal-old", "old");
        fixture.CopyDump("minimal-new", "new");
        await using var client = McpTestClient.Start(typeof(Program).Assembly.Location, fixture.Root);

        var initialized = await client.RequestAsync("initialize", new()
        {
            ["protocolVersion"] = "2025-06-18",
            ["capabilities"] = new JsonObject(),
            ["clientInfo"] = new JsonObject { ["name"] = "rtti-diff-tests", ["version"] = "1.0" },
        });
        Assert.AreEqual("rtti-diff-explorer", initialized["result"]?["serverInfo"]?["name"]?.GetValue<string>());
        StringAssert.StartsWith(initialized["result"]?["instructions"]?.GetValue<string>() ?? string.Empty,
            "Start with get_server_status");
        await client.NotifyAsync("notifications/initialized");

        var listed = await client.RequestAsync("tools/list");
        var tools = listed["result"]?["tools"]?.AsArray() ?? throw new AssertFailedException("Missing MCP tools.");
        CollectionAssert.AreEqual(new[]
        {
            "get_server_status", "list_allowed_folders", "list_dumps", "validate_dump", "list_reports", "get_report_summary",
            "search_changes", "list_affected_owners", "get_change_details", "get_entity_context", "get_source_fragments", "compare_dumps", "get_job_status",
            "cancel_job", "export_context_pack",
        }, tools.Select(item => item?["name"]?.GetValue<string>()).ToArray());
        Assert.IsTrue(tools.Single(item => item?["name"]?.GetValue<string>() == "get_server_status")?
            ["annotations"]?["readOnlyHint"]?.GetValue<bool>());
        Assert.IsFalse(tools.Single(item => item?["name"]?.GetValue<string>() == "compare_dumps")?
            ["annotations"]?["readOnlyHint"]?.GetValue<bool>());

        var status = await CallAsync(client, "get_server_status", new());
        Assert.AreEqual("1.1", status["data"]?["contractVersion"]?.GetValue<string>());
        var customRoot = fixture.CopyDump("minimal-old", "custom-live", "Custom");
        await fixture.SaveSettingsAsync(GuiSettings.Default with { AdditionalAllowedRoots = [customRoot] });
        var allowed = await CallAsync(client, "list_allowed_folders", new());
        Assert.IsTrue(allowed["data"]?.AsArray().Any(item =>
            item?["path"]?.GetValue<string>() == customRoot && item?["kind"]?.GetValue<string>() == "Allowed"));
        var refreshedDumps = await CallAsync(client, "list_dumps", new());
        Assert.IsTrue(refreshedDumps["data"]?["items"]?.AsArray().Any(item =>
            item?["displayName"]?.GetValue<string>() == "custom-live"));
        await fixture.SaveSettingsAsync(GuiSettings.Default);
        var dumps = await CallAsync(client, "list_dumps", new());
        var dumpItems = dumps["data"]?["items"]?.AsArray() ?? throw new AssertFailedException("Missing dump list.");
        Assert.AreEqual(2, dumpItems.Count);
        var oldId = dumpItems.Single(item => item?["displayName"]?.GetValue<string>() == "old")?["id"]?.GetValue<string>();
        var newId = dumpItems.Single(item => item?["displayName"]?.GetValue<string>() == "new")?["id"]?.GetValue<string>();
        var accepted = await CallAsync(client, "compare_dumps", new()
        {
            ["oldDumpId"] = oldId,
            ["newDumpId"] = newId,
            ["outputName"] = "stdio-comparison",
            ["formats"] = new JsonArray("Json"),
        });
        var jobId = accepted["data"]?["jobId"]?.GetValue<string>() ?? throw new AssertFailedException("Missing job ID.");
        var cancelled = await CallAsync(client, "cancel_job", new() { ["jobId"] = jobId });
        Assert.IsNotNull(cancelled["data"]?["cancellationRequested"]);

        var (exitCode, standardError) = await client.CloseInputAndWaitAsync();
        Assert.AreEqual(0, exitCode);
        StringAssert.Contains(standardError, "MCP stdio server starting");
        Assert.IsTrue(client.StdoutLines.Count >= 4);
        Assert.IsTrue(client.StdoutLines.All(line => JsonNode.Parse(line) is JsonObject));
    }

    private static async Task<JsonObject> CallAsync(McpTestClient client, string name, JsonObject arguments)
    {
        var response = await client.RequestAsync("tools/call", new()
        {
            ["name"] = name,
            ["arguments"] = arguments,
        });
        Assert.IsNull(response["error"], response.ToJsonString());
        var result = response["result"]?.AsObject() ?? throw new AssertFailedException("Missing tool result.");
        Assert.IsFalse(result["isError"]?.GetValue<bool>() ?? false, response.ToJsonString());
        return result["structuredContent"]?.AsObject()
            ?? throw new AssertFailedException("Missing structured tool content: " + response.ToJsonString());
    }

    private sealed class McpProcessFixture : IDisposable
    {
        public McpProcessFixture()
        {
            Root = Path.Combine(Path.GetTempPath(), $"rtti-mcp-process-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path.Combine(Root, "Dumps"));
        }

        public string Root { get; }

        public string CopyDump(string fixtureName, string destinationName, string rootName = "Dumps")
        {
            var source = Path.Combine(AppContext.BaseDirectory, "Fixtures", fixtureName);
            var destinationRoot = Path.Combine(Root, rootName);
            var destination = Path.Combine(destinationRoot, destinationName);
            foreach (var directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(directory.Replace(source, destination, StringComparison.Ordinal));
            Directory.CreateDirectory(destination);
            foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                var target = file.Replace(source, destination, StringComparison.Ordinal);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
            return destinationRoot;
        }

        public Task SaveSettingsAsync(GuiSettings settings) => new GuiSettingsStore()
            .SaveAsync(Path.Combine(Root, "settings.json"), settings, CancellationToken.None);

        public void Dispose()
        {
            if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
        }
    }
}
