namespace RttiDiffAnalyzer.Cli;

public static class ApplicationModeRouter
{
    public static ApplicationMode Select(IReadOnlyList<string> args, ConsoleContext console)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(console);

        if (args.Count > 0)
        {
            if (args.Count == 2 && args[0] == "mcp" && args[1] == "--stdio") return ApplicationMode.Mcp;
            return args.Count == 1 && args[0] == "--guided"
                ? ApplicationMode.Guided
                : ApplicationMode.Cli;
        }

        return console.IsInteractive
            ? ApplicationMode.Guided
            : ApplicationMode.RedirectedUsage;
    }
}
