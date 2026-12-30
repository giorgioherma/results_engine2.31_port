using System.Text.Json.Nodes;
using RttiDiffAnalyzer.Cli.Mcp;
using RttiDiffAnalyzer.Cli.Integration.Mcp;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class McpContractSnapshotTests
{
    [TestMethod]
    public void ReadToolContractIsVersionedStableAndReadOnly()
    {
        var definitions = ExplorerMcpTools.Definitions;

        CollectionAssert.AreEqual(new[]
        {
            "get_server_status",
            "list_allowed_folders",
            "list_dumps",
            "validate_dump",
            "list_reports",
            "get_report_summary",
            "search_changes",
            "list_affected_owners",
            "get_change_details",
            "get_entity_context",
            "get_source_fragments",
            "compare_dumps",
            "get_job_status",
            "cancel_job",
            "export_context_pack",
        }, definitions.Select(item => item.Name).ToArray());
        Assert.AreEqual(15, definitions.Count);
        Assert.IsTrue(definitions.Take(11).All(item => item.ReadOnly));
        Assert.IsTrue(definitions.All(item => item.Description.Length is >= 20 and <= 160));
        Assert.IsTrue(definitions.All(item => JsonNode.Parse(item.InputSchemaJson)?["type"]?.GetValue<string>() == "object"));
        Assert.IsFalse(definitions.Any(item => item.InputSchemaJson.Contains("\"path\"", StringComparison.OrdinalIgnoreCase)));
        Assert.AreEqual("1.1", ExplorerMcpTools.ContractVersion);
        CollectionAssert.AreEqual(definitions.Select(item => item.Name).ToArray(), McpToolCatalog.Names.ToArray());
        Assert.IsTrue(definitions.Single(item => item.Name == "list_allowed_folders").ReadOnly);
        Assert.IsFalse(definitions.Where(item => item.Name != "list_allowed_folders").Any(item =>
            item.Name.StartsWith("add_", StringComparison.OrdinalIgnoreCase) ||
            item.Name.StartsWith("remove_", StringComparison.OrdinalIgnoreCase) ||
            item.Name.StartsWith("grant_", StringComparison.OrdinalIgnoreCase) ||
            item.Name.StartsWith("allow_", StringComparison.OrdinalIgnoreCase)));
        StringAssert.Contains(McpApplication.ServerInstructions, "ask the user");
        StringAssert.Contains(McpApplication.ServerInstructions, "Settings > Add allowed folder");
    }

    [TestMethod]
    public void PagingAndIdentifierSchemasRemainExact()
    {
        AssertSchema("list_dumps", """
            {"type":"object","properties":{"pageSize":{"type":"integer","minimum":1,"maximum":100},"cursor":{"type":"string"}},"additionalProperties":false}
            """);
        AssertSchema("validate_dump", """
            {"type":"object","properties":{"dumpId":{"type":"string","minLength":1}},"required":["dumpId"],"additionalProperties":false}
            """);
        AssertSchema("get_report_summary", """
            {"type":"object","properties":{"reportId":{"type":"string","minLength":1}},"required":["reportId"],"additionalProperties":false}
            """);
        AssertSchema("get_change_details", """
            {"type":"object","properties":{"reportId":{"type":"string","minLength":1},"changeId":{"type":"string","minLength":1}},"required":["reportId","changeId"],"additionalProperties":false}
            """);
        AssertSchema("list_affected_owners", """
            {"type":"object","properties":{"reportId":{"type":"string","minLength":1},"severities":{"type":"array","items":{"type":"string"}},"domains":{"type":"array","items":{"type":"string"}},"pageSize":{"type":"integer","minimum":1,"maximum":100},"cursor":{"type":"string"}},"required":["reportId"],"additionalProperties":false}
            """);
        AssertSchema("get_source_fragments", """
            {"type":"object","properties":{"reportId":{"type":"string","minLength":1},"changeId":{"type":"string","minLength":1}},"required":["reportId","changeId"],"additionalProperties":false}
            """);
    }

    private static void AssertSchema(string name, string expected)
    {
        var actual = ExplorerMcpTools.Definitions.Single(item => item.Name == name).InputSchemaJson;
        Assert.IsTrue(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual)), $"Schema changed for {name}.");
    }
}
