using System.Reflection;
namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ProgramEntryPointTests
{
    [TestMethod]
    public void GuiEntryPointIsSynchronousAndStaWhileCliEntryPointRemainsConsoleSafe()
    {
        var guiMain = typeof(RttiDiffExplorer.Desktop.Wpf.Program).GetMethod(
            nameof(RttiDiffExplorer.Desktop.Wpf.Program.Main),
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            types: Type.EmptyTypes,
            modifiers: null);
        var cliMain = typeof(RttiDiffAnalyzer.Cli.Program).GetMethod(
            nameof(RttiDiffAnalyzer.Cli.Program.Main),
            BindingFlags.Public | BindingFlags.Static,
            binder: null,
            types: [typeof(string[])],
            modifiers: null);

        Assert.IsNotNull(guiMain);
        Assert.AreEqual(typeof(int), guiMain.ReturnType);
        Assert.IsTrue(guiMain.IsDefined(typeof(STAThreadAttribute), inherit: false));
        Assert.IsNotNull(cliMain);
        Assert.AreEqual(typeof(int), cliMain.ReturnType);
        Assert.IsFalse(cliMain.IsDefined(typeof(STAThreadAttribute), inherit: false));
    }
}
