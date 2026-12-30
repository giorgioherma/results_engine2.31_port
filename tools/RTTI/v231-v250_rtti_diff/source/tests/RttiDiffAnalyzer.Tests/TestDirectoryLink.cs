using System.Diagnostics;

namespace RttiDiffAnalyzer.Tests;

internal static class TestDirectoryLink
{
    public static bool TryCreate(string linkPath, string targetPath, out string diagnostic)
    {
        try
        {
            Directory.CreateSymbolicLink(linkPath, targetPath);
            diagnostic = string.Empty;
            return true;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            diagnostic = exception.Message;
        }

        if (!OperatingSystem.IsWindows()) return false;
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/d /c mklink /J \"{linkPath}\" \"{targetPath}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        });
        if (process is null) return false;
        process.WaitForExit();
        diagnostic = string.Join(' ', diagnostic, process.StandardOutput.ReadToEnd(), process.StandardError.ReadToEnd()).Trim();
        return process.ExitCode == 0 && Directory.Exists(linkPath);
    }
}
