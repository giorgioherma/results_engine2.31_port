namespace RttiDiffAnalyzer.Input;

public sealed record DumpReadLimits(
    int MaxArchiveEntries,
    int MaxSupportedDocuments,
    long MaxDocumentBytes,
    long MaxSupportedBytes,
    long MaxAdvertisedBytes,
    double MaxCompressionRatio,
    int MaxLogicalPathLength)
{
    public static DumpReadLimits Default { get; } = new(
        100_000,
        50_000,
        16L * 1024 * 1024,
        1L * 1024 * 1024 * 1024,
        2L * 1024 * 1024 * 1024,
        200d,
        1024);
}
