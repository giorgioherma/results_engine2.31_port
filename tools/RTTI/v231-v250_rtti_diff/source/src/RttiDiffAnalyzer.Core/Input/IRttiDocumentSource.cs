using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Input;

public sealed record RttiDocument(string LogicalPath, byte[] Utf8Json);

public sealed record RttiDocumentInfo(string LogicalPath, long ByteLength);

public sealed record SourceFingerprint(string? ContainerHash, string ContentHash);

public interface IRttiDocumentSource
{
    string DisplayName { get; }

    DumpSourceKind SourceKind { get; }

    SourceFingerprint Fingerprint { get; }

    IReadOnlyList<RttiDocumentInfo> Documents { get; }

    ValueTask<RttiDocument?> ReadDocumentAsync(string logicalPath, CancellationToken cancellationToken);

    IAsyncEnumerable<RttiDocument> ReadDocumentsAsync(CancellationToken cancellationToken);
}

internal sealed record DocumentDigest(string LogicalPath, long Length, string Sha256);
