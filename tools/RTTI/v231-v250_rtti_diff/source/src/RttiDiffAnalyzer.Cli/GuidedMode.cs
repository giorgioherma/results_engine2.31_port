namespace RttiDiffAnalyzer.Cli;

public static class GuidedMode
{
    public static CliOptions? Collect(ConsoleContext console, out bool cancelled)
    {
        ArgumentNullException.ThrowIfNull(console);
        cancelled = false;
        var oldPath = Prompt(console, "Old RTTI dump path: ");
        var newPath = Prompt(console, "New RTTI dump path: ");
        var output = Prompt(console, "Output directory: ");
        if (string.IsNullOrWhiteSpace(oldPath) || string.IsNullOrWhiteSpace(newPath) || string.IsNullOrWhiteSpace(output))
        {
            console.Error.WriteLine("All three paths are required.");
            return null;
        }

        console.Output.Write("Proceed? [y/N] ");
        var confirmation = console.Input.ReadLine();
        if (!string.Equals(confirmation, "y", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(confirmation, "yes", StringComparison.OrdinalIgnoreCase))
        {
            cancelled = true;
            console.Error.WriteLine("Comparison cancelled.");
            return null;
        }

        return new(oldPath, newPath, null, null, output, CliReportFormat.All, false, false, false, false, false, false);
    }

    private static string? Prompt(ConsoleContext console, string prompt)
    {
        console.Output.Write(prompt);
        return console.Input.ReadLine();
    }
}
