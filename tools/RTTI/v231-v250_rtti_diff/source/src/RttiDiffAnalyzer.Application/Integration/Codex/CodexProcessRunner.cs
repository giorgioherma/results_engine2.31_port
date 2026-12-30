using System.Diagnostics;

namespace RttiDiffAnalyzer.Cli.Integration.Codex;

public sealed record CodexProcessResult(
    bool Started,
    int ExitCode,
    string StandardOutput,
    string StandardError);

public interface ICodexProcessRunner
{
    Task<CodexProcessResult> RunAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken);
}

public sealed class CodexProcessRunner : ICodexProcessRunner
{
    public async Task<CodexProcessResult> RunAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(arguments);

        var startInfo = new ProcessStartInfo
        {
            FileName = "codex",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            using var process = new Process { StartInfo = startInfo };
            if (!process.Start())
            {
                return new(false, -1, string.Empty, "Codex CLI could not be started.");
            }

            var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderr = process.StandardError.ReadToEndAsync(cancellationToken);

            try
            {
                await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }

                throw;
            }

            return new(
                true,
                process.ExitCode,
                await stdout.ConfigureAwait(false),
                await stderr.ConfigureAwait(false));
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or FileNotFoundException)
        {
            return new(false, -1, string.Empty, exception.Message);
        }
    }
}
