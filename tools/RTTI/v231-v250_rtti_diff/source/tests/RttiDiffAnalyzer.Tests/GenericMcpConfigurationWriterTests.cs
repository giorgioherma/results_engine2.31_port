using System.Text.Json;
using RttiDiffAnalyzer.Cli.Integration.Mcp;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class GenericMcpConfigurationWriterTests
{
    [TestMethod]
    public void JsonAndTomlAreVendorNeutralEscapedAndContainNoSecrets()
    {
        var executable = "C:\\Tools\\RTTI \"Diff\" Explorer.exe";
        var writer = new GenericMcpConfigurationWriter();

        var json = writer.CreateJson(executable);
        var toml = writer.CreateToml(executable);

        using var document = JsonDocument.Parse(json);
        var server = document.RootElement.GetProperty("mcpServers").GetProperty("rttiDiffExplorer");
        Assert.AreEqual(executable, server.GetProperty("command").GetString());
        CollectionAssert.AreEqual(new[] { "mcp", "--stdio" }, server.GetProperty("args").EnumerateArray()
            .Select(item => item.GetString()).ToArray());
        StringAssert.Contains(toml, "[mcp_servers.rttiDiffExplorer]");
        StringAssert.Contains(toml, "command = \"C:\\\\Tools\\\\RTTI \\\"Diff\\\" Explorer.exe\"");
        Assert.IsFalse((json + toml).Contains("token", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse((json + toml).Contains("secret", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void GuiExecutableIsMigratedToSiblingCliHost()
    {
        var gui = @"C:\Tools\RTTI Diff Explorer\RTTIDiffExplorer.exe";
        var cli = @"C:\Tools\RTTI Diff Explorer\RTTIDiffExplorer.Cli.exe";
        var writer = new GenericMcpConfigurationWriter();

        var json = writer.CreateJson(gui);
        var toml = writer.CreateToml(gui);

        using var document = JsonDocument.Parse(json);
        Assert.AreEqual(cli, document.RootElement.GetProperty("mcpServers")
            .GetProperty("rttiDiffExplorer").GetProperty("command").GetString());
        StringAssert.Contains(toml, "RTTIDiffExplorer.Cli.exe");
        Assert.IsFalse(toml.Contains("command = \"C:\\\\Tools\\\\RTTI Diff Explorer\\\\RTTIDiffExplorer.exe\"", StringComparison.Ordinal));
    }
}
