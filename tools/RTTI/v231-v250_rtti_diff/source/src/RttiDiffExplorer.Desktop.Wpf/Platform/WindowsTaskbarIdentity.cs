using System.Runtime.InteropServices;

namespace RttiDiffExplorer.Desktop.Wpf.Platform;

internal static class WindowsTaskbarIdentity
{
    private const string AppUserModelId = "DShadow.RttiDiffExplorer";

    public static void TryApply()
    {
        try
        {
            _ = SetCurrentProcessExplicitAppUserModelID(AppUserModelId);
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            // Taskbar grouping remains functional with the executable identity on older Windows builds.
        }
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SetCurrentProcessExplicitAppUserModelID(string appId);
}
