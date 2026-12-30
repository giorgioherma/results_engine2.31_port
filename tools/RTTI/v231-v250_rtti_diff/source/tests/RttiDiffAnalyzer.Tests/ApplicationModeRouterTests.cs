using RttiDiffAnalyzer.Cli;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ApplicationModeRouterTests
{
    [DataTestMethod]
    [DataRow("--help")]
    [DataRow("--version")]
    [DataRow("compare")]
    public void ArgumentsSelectCliMode(string firstArgument)
    {
        var mode = ApplicationModeRouter.Select([firstArgument], Console(inputRedirected: false, outputRedirected: false));

        Assert.AreEqual(ApplicationMode.Cli, mode);
    }

    [TestMethod]
    public void ExplicitGuidedFlagSelectsGuidedMode()
    {
        var mode = ApplicationModeRouter.Select(["--guided"], Console(inputRedirected: false, outputRedirected: false));

        Assert.AreEqual(ApplicationMode.Guided, mode);
    }

    [TestMethod]
    public void ExactStdioArgumentsSelectMcpMode()
    {
        var mode = ApplicationModeRouter.Select(["mcp", "--stdio"], Console(inputRedirected: true, outputRedirected: true));

        Assert.AreEqual(ApplicationMode.Mcp, mode);
    }

    [DataTestMethod]
    [DataRow("mcp")]
    [DataRow("mcp", "--http")]
    [DataRow("mcp", "--stdio", "extra")]
    public void IncompleteOrExtraMcpArgumentsRemainCliUsageErrors(params string[] arguments)
    {
        var mode = ApplicationModeRouter.Select(arguments, Console(inputRedirected: true, outputRedirected: true));

        Assert.AreEqual(ApplicationMode.Cli, mode);
    }

    [TestMethod]
    public void InteractiveNoArgumentsSelectsGuidedMode()
    {
        var mode = ApplicationModeRouter.Select([], Console(inputRedirected: false, outputRedirected: false));

        Assert.AreEqual(ApplicationMode.Guided, mode);
    }

    [DataTestMethod]
    [DataRow(true, false)]
    [DataRow(false, true)]
    [DataRow(true, true)]
    public void RedirectedNoArgumentsSelectUsageMode(bool inputRedirected, bool outputRedirected)
    {
        var mode = ApplicationModeRouter.Select([], Console(inputRedirected, outputRedirected));

        Assert.AreEqual(ApplicationMode.RedirectedUsage, mode);
    }

    private static ConsoleContext Console(bool inputRedirected, bool outputRedirected) =>
        new(new StringReader(string.Empty), new StringWriter(), new StringWriter(), inputRedirected, outputRedirected);
}
