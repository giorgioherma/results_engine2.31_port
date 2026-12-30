namespace RttiDiffAnalyzer.Cli;

public sealed record ConsoleContext(
    TextReader Input,
    TextWriter Output,
    TextWriter Error,
    bool IsInputRedirected,
    bool IsOutputRedirected)
{
    public bool IsInteractive => !IsInputRedirected && !IsOutputRedirected;

    public static ConsoleContext SystemConsole() =>
        new(Console.In, Console.Out, Console.Error, Console.IsInputRedirected, Console.IsOutputRedirected);
}
