using System.IO.Compression;
using System.Runtime.CompilerServices;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Input;

public sealed class ZipDumpSource : IRttiDocumentSource
{
    private readonly string _path;
    private readonly DumpReadLimits _limits;
    private readonly IReadOnlyList<Entry> _entries;
    private readonly IReadOnlyDictionary<string, Entry> _entriesByLogicalPath;

    private ZipDumpSource(string path, DumpReadLimits limits, IReadOnlyList<Entry> entries, SourceFingerprint fingerprint)
    {
        _path = path;
        _limits = limits;
        _entries = entries;
        _entriesByLogicalPath = entries.ToDictionary(entry => entry.LogicalPath, StringComparer.Ordinal);
        Fingerprint = fingerprint;
        DisplayName = Path.GetFileName(path);
        Documents = Array.AsReadOnly(entries
            .Select(entry => new RttiDocumentInfo(entry.LogicalPath, entry.Length))
            .ToArray());
    }

    public string DisplayName { get; }

    public DumpSourceKind SourceKind => DumpSourceKind.Zip;

    public SourceFingerprint Fingerprint { get; }

    public IReadOnlyList<RttiDocumentInfo> Documents { get; }

    public static async Task<ZipDumpSource> OpenAsync(string path, DumpReadLimits limits, CancellationToken cancellationToken)
    {
        DirectoryDumpSource.ValidateLimits(limits);
        var fullPath = Path.GetFullPath(path);
        using var archive = ZipFile.OpenRead(fullPath);
        if (archive.Entries.Count > limits.MaxArchiveEntries)
        {
            throw new InvalidDataException("Archive contains too many entries.");
        }

        var advertisedTotal = archive.Entries.Sum(entry => entry.Length);
        if (advertisedTotal > limits.MaxAdvertisedBytes)
        {
            throw new InvalidDataException("Archive exceeds the configured advertised-size limit.");
        }

        var all = new List<Entry>(archive.Entries.Count);
        foreach (var entry in archive.Entries)
        {
            var isDirectory = entry.FullName.EndsWith("/", StringComparison.Ordinal) || entry.FullName.EndsWith('\\');
            var logical = DumpPath.NormalizeAndValidate(entry.FullName, isDirectory, limits.MaxLogicalPathLength);
            if (entry.Length > 0 && entry.CompressedLength == 0)
            {
                throw new InvalidDataException($"Non-empty entry has zero compressed length: {logical}");
            }

            if (entry.Length > 0 && entry.Length / (double)entry.CompressedLength > limits.MaxCompressionRatio)
            {
                throw new InvalidDataException($"Entry exceeds the configured compression ratio: {logical}");
            }

            all.Add(new(logical, entry.FullName, isDirectory, entry.Length));
        }

        DumpPath.ValidateNoCollisions(all.Select(entry => (entry.LogicalPath, entry.IsDirectory)));
        var supported = all.Where(entry => !entry.IsDirectory && DumpPath.IsSupportedDocument(entry.LogicalPath))
            .OrderBy(entry => entry.LogicalPath, StringComparer.Ordinal)
            .ToArray();
        DirectoryDumpSource.ValidateSupported(supported.Length, supported.Sum(entry => entry.Length), supported.Select(entry => entry.Length), limits);

        var byFullName = archive.Entries.ToDictionary(entry => entry.FullName, StringComparer.Ordinal);
        var digests = new List<DocumentDigest>(supported.Length);
        foreach (var entry in supported)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var stream = byFullName[entry.ArchivePath].Open();
            digests.Add(await SourceFingerprintBuilder.DigestDocumentAsync(
                entry.LogicalPath, entry.Length, stream, limits.MaxDocumentBytes, cancellationToken).ConfigureAwait(false));
        }

        var containerHash = await SourceFingerprintBuilder.ComputeFileHashAsync(fullPath, cancellationToken).ConfigureAwait(false);
        return new(fullPath, limits, supported, new(containerHash, SourceFingerprintBuilder.ComputeContentHash(digests)));
    }

    public async ValueTask<RttiDocument?> ReadDocumentAsync(
        string logicalPath,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(logicalPath);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_entriesByLogicalPath.TryGetValue(logicalPath, out var expected))
        {
            return null;
        }

        using var archive = ZipFile.OpenRead(_path);
        cancellationToken.ThrowIfCancellationRequested();
        if (archive.Entries.Count > _limits.MaxArchiveEntries ||
            archive.Entries.Sum(entry => entry.Length) > _limits.MaxAdvertisedBytes)
        {
            throw new InvalidDataException("Archive changed and now exceeds configured limits.");
        }

        var matches = archive.Entries
            .Where(entry => string.Equals(entry.FullName, expected.ArchivePath, StringComparison.Ordinal))
            .ToArray();
        if (matches.Length != 1)
        {
            throw new InvalidDataException($"Archive entry changed while reading: {expected.LogicalPath}");
        }

        var entry = matches[0];
        ValidateTargetedEntry(entry, expected, _limits);
        await using var stream = entry.Open();
        var bytes = await SourceFingerprintBuilder.ReadBoundedAsync(
            stream,
            _limits.MaxDocumentBytes,
            cancellationToken).ConfigureAwait(false);
        if (bytes.LongLength != expected.Length)
        {
            throw new InvalidDataException($"Archive entry length changed while reading: {expected.LogicalPath}");
        }

        return new(expected.LogicalPath, bytes);
    }

    public async IAsyncEnumerable<RttiDocument> ReadDocumentsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var archive = ZipFile.OpenRead(_path);
        var byFullName = archive.Entries.ToDictionary(entry => entry.FullName, StringComparer.Ordinal);
        foreach (var entry in _entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var stream = byFullName[entry.ArchivePath].Open();
            var bytes = await SourceFingerprintBuilder.ReadBoundedAsync(stream, _limits.MaxDocumentBytes, cancellationToken).ConfigureAwait(false);
            if (bytes.LongLength != entry.Length)
            {
                throw new InvalidDataException($"Entry length changed while reading: {entry.LogicalPath}");
            }

            yield return new(entry.LogicalPath, bytes);
        }
    }

    private static void ValidateTargetedEntry(ZipArchiveEntry entry, Entry expected, DumpReadLimits limits)
    {
        if (entry.Length != expected.Length || entry.Length > limits.MaxDocumentBytes)
        {
            throw new InvalidDataException($"Archive entry length changed while reading: {expected.LogicalPath}");
        }

        if (entry.Length > 0 && entry.CompressedLength == 0)
        {
            throw new InvalidDataException($"Non-empty entry has zero compressed length: {expected.LogicalPath}");
        }

        if (entry.Length > 0 && entry.Length / (double)entry.CompressedLength > limits.MaxCompressionRatio)
        {
            throw new InvalidDataException($"Entry exceeds the configured compression ratio: {expected.LogicalPath}");
        }
    }

    private sealed record Entry(string LogicalPath, string ArchivePath, bool IsDirectory, long Length);
}
