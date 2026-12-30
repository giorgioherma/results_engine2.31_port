using RttiDiffAnalyzer.Discovery;

namespace RttiDiffAnalyzer.Cli.Gui;

public interface IDumpLibraryScanner
{
    Task<IReadOnlyList<DumpCandidate>> ScanAsync(string dumpsRoot, CancellationToken cancellationToken);
}

public sealed class DumpLibraryScanner : IDumpLibraryScanner
{
    public Task<IReadOnlyList<DumpCandidate>> ScanAsync(string dumpsRoot, CancellationToken cancellationToken) =>
        DumpLibrary.ScanAsync(dumpsRoot, cancellationToken);
}
