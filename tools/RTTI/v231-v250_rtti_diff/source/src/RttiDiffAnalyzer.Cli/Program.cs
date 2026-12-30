using RttiDiffAnalyzer.Cli.Mcp;

namespace RttiDiffAnalyzer.Cli;

public static class Program
{
    public static int Main(string[] args)
    {
        var console = ConsoleContext.SystemConsole();
        var mode = ApplicationModeRouter.Select(args, console);
        if (mode == ApplicationMode.Mcp)
        {
            return RunMcpAsync(console).GetAwaiter().GetResult();
        }

        var effectiveArgs = mode == ApplicationMode.Guided ? new[] { "--guided" } : args;
        return RunCliAsync(effectiveArgs, console).GetAwaiter().GetResult();
    }

    private static async Task<int> RunMcpAsync(ConsoleContext console)
    {
        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler handler = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += handler;
        try
        {
            return await new McpApplication().RunAsync(Console.OpenStandardInput(), Console.OpenStandardOutput(),
                console.Error, cancellation.Token).ConfigureAwait(false);
        }
        finally { Console.CancelKeyPress -= handler; }
    }

    private static async Task<int> RunCliAsync(string[] args, ConsoleContext console)
    {
        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler handler = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += handler;
        var application = new CliApplication(
            console,
            new DefaultCliComparisonRunner(),
            new ShellHtmlReportLauncher());
        try
        {
            return await application.RunAsync(args, cancellation.Token).ConfigureAwait(false);
        }
        finally
        {
            Console.CancelKeyPress -= handler;
        }
    }
}
