using System.Reflection.PortableExecutable;
using RttiDiffAnalyzer.Cli;
using RttiDiffExplorer.Desktop.Wpf;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ExecutableSubsystemTests
{
    [TestMethod]
    public void GuiAssemblyUsesWindowsSubsystemAndPublicName()
    {
        var assembly = typeof(WpfGuiApplication).Assembly;

        Assert.AreEqual("RTTIDiffExplorer", assembly.GetName().Name);
        Assert.AreEqual(Subsystem.WindowsGui, ReadSubsystem(assembly.Location));
    }

    [TestMethod]
    public void CliAssemblyUsesConsoleSubsystemAndDedicatedName()
    {
        var assembly = typeof(RttiDiffAnalyzer.Cli.Program).Assembly;

        Assert.AreEqual("RTTIDiffExplorer.Cli", assembly.GetName().Name);
        Assert.AreEqual(Subsystem.WindowsCui, ReadSubsystem(assembly.Location));
    }

    private static Subsystem ReadSubsystem(string assemblyPath)
    {
        using var stream = File.OpenRead(assemblyPath);
        using var reader = new PEReader(stream);
        return reader.PEHeaders.PEHeader?.Subsystem
            ?? throw new InvalidDataException($"'{assemblyPath}' has no PE header.");
    }
}
