namespace RttiDiffAnalyzer.Input;

public static class DumpSourceFactory
{
    public static Task<IRttiDocumentSource> OpenAsync(
        string path,
        DumpReadLimits limits,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(limits);

        if (Directory.Exists(path))
        {
            return OpenDirectoryAsync(path, limits, cancellationToken);
        }

        if (File.Exists(path) && string.Equals(Path.GetExtension(path), ".zip", StringComparison.OrdinalIgnoreCase))
        {
            return OpenZipAsync(path, limits, cancellationToken);
        }

        throw new InvalidDataException($"Input is neither a directory nor a ZIP archive: {path}");
    }

    private static async Task<IRttiDocumentSource> OpenDirectoryAsync(
        string path,
        DumpReadLimits limits,
        CancellationToken cancellationToken) =>
        await DirectoryDumpSource.OpenAsync(path, limits, cancellationToken).ConfigureAwait(false);

    private static async Task<IRttiDocumentSource> OpenZipAsync(
        string path,
        DumpReadLimits limits,
        CancellationToken cancellationToken) =>
        await ZipDumpSource.OpenAsync(path, limits, cancellationToken).ConfigureAwait(false);
}
