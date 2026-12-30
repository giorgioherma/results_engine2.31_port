using RttiDiffAnalyzer.Cli;
using RttiDiffExplorer.Desktop.Wpf;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ModeIsolationContractTests
{
    [TestMethod]
    public void ConsoleHostDoesNotReferenceDesktopWpfAssembly()
    {
        var assembly = typeof(RttiDiffAnalyzer.Cli.Program).Assembly;

        Assert.IsFalse(assembly.GetReferencedAssemblies().Any(reference =>
            reference.Name == "RTTIDiffExplorer" ||
            reference.Name == "RttiDiffExplorer.Desktop.Wpf"));
    }

    [TestMethod]
    public void DesktopHostDoesNotReferenceConsoleAssembly()
    {
        var assembly = typeof(WpfGuiApplication).Assembly;

        Assert.IsFalse(assembly.GetReferencedAssemblies().Any(reference =>
            reference.Name == "RTTIDiffExplorer.Cli"));
    }
}
