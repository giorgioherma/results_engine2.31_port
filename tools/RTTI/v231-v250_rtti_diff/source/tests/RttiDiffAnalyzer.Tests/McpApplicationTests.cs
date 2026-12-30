using System.Text;
using RttiDiffAnalyzer.Cli.Mcp;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class McpApplicationTests
{
    [TestMethod]
    public async Task StartupDiagnosticsNeverEnterProtocolOutput()
    {
        using var fixture = new ApplicationFixture();
        await using var input = new MemoryStream();
        await using var output = new MemoryStream();
        using var diagnostics = new StringWriter();
        IMcpApplication application = new McpApplication(fixture.Paths, RttiDiffAnalyzer.Cli.Gui.GuiSettings.Default);

        var exitCode = await application.RunAsync(input, output, diagnostics, CancellationToken.None);

        Assert.AreEqual(0, exitCode);
        Assert.AreEqual(0, output.Length);
        StringAssert.Contains(diagnostics.ToString(), "MCP");
    }

    [TestMethod]
    public void PublicContractUsesCallerOwnedStreams()
    {
        var method = typeof(IMcpApplication).GetMethod(nameof(IMcpApplication.RunAsync));

        Assert.IsNotNull(method);
        CollectionAssert.AreEqual(
            new[] { typeof(Stream), typeof(Stream), typeof(TextWriter), typeof(CancellationToken) },
            method.GetParameters().Select(parameter => parameter.ParameterType).ToArray());
    }

    private sealed class ApplicationFixture : IDisposable
    {
        public ApplicationFixture()
        {
            Root = Path.Combine(Path.GetTempPath(), $"rtti-mcp-app-{Guid.NewGuid():N}");
            Paths = new(Root, Path.Combine(Root, "Dumps"), Path.Combine(Root, "Reports"),
                Path.Combine(Root, "settings.json"), Path.Combine(Root, "Logs"));
        }

        public string Root { get; }
        public RttiDiffAnalyzer.Cli.Gui.ApplicationPaths Paths { get; }
        public void Dispose() { if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true); }
    }
}
