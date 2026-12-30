using System.IO;
using System.Runtime.InteropServices;

namespace RttiDiffExplorer.Desktop.Wpf.Platform;

public sealed class WindowsShortcutService
{
    public void CreateShortcut(string executablePath, string shortcutPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(shortcutPath);

        var target = Path.GetFullPath(executablePath);
        if (!File.Exists(target))
        {
            throw new FileNotFoundException("The shortcut target does not exist.", target);
        }

        var destination = Path.GetFullPath(shortcutPath);
        if (!string.Equals(Path.GetExtension(destination), ".lnk", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Windows shortcuts must use the .lnk extension.", nameof(shortcutPath));
        }

        var parent = Path.GetDirectoryName(destination);
        if (string.IsNullOrWhiteSpace(parent))
        {
            throw new ArgumentException("The shortcut destination must include a directory.", nameof(shortcutPath));
        }

        Directory.CreateDirectory(parent);
        var shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new PlatformNotSupportedException("Windows Script Host is unavailable.");
        object? shell = null;
        object? shortcut = null;
        try
        {
            shell = Activator.CreateInstance(shellType)
                ?? throw new PlatformNotSupportedException("Windows Script Host could not be started.");
            shortcut = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, [destination])
                ?? throw new PlatformNotSupportedException("Windows Script Host could not create the shortcut.");
            var shortcutType = shortcut.GetType();
            shortcutType.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, shortcut, [target]);
            shortcutType.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, shortcut, [Path.GetDirectoryName(target)!]);
            shortcutType.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, shortcut, [$"{target},0"]);
            shortcutType.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, shortcut, ["RTTI Diff Explorer"]);
            shortcutType.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, shortcut, null);
        }
        finally
        {
            Release(shortcut);
            Release(shell);
        }
    }

    private static void Release(object? value)
    {
        if (value is not null && Marshal.IsComObject(value)) Marshal.FinalReleaseComObject(value);
    }
}
