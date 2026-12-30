using System.Diagnostics;
using System.IO;
using RttiDiffAnalyzer.Cli;
using RttiDiffAnalyzer.Cli.Gui;

namespace RttiDiffExplorer.Desktop.Wpf.Platform;

public sealed class WindowsShellLauncher : IShellLocationLauncher, IHtmlReportLauncher
{
    public void OpenFolder(string path) => Launch(path);

    public void OpenFile(string path) => Launch(path);

    public void Open(string path) => OpenFile(path);

    private static void Launch(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _ = Process.Start(new ProcessStartInfo
        {
            FileName = Path.GetFullPath(path),
            UseShellExecute = true,
        });
    }
}
