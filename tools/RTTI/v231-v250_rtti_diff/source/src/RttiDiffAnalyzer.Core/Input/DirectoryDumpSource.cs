using System.Runtime.CompilerServices;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Input;

public sealed class DirectoryDumpSource : IRttiDocumentSource
{
    private readonly string _root;
    private readonly DumpReadLimits _limits;
    private readonly IReadOnlyList<Entry> _entries;
    private readonly IReadOnlyDictionary<string, Entry> _entriesByLogicalPath;

    private DirectoryDumpSource(string root, DumpReadLimits limits, IReadOnlyList<Entry> entries, SourceFingerprint fingerprint)
    {
        _root = root;
        _limits = limits;
        _entries = entries;
        _entriesByLogicalPath = entries.ToDictionary(entry => entry.LogicalPath, StringComparer.Ordinal);
        Fingerprint = fingerprint;
        DisplayName = new DirectoryInfo(root).Name;
        Documents = Array.AsReadOnly(entries
            .Select(entry => new RttiDocumentInfo(entry.LogicalPath, entry.Length))
            .ToArray());
    }

    public string DisplayName { get; }

    public DumpSourceKind SourceKind => DumpSourceKind.Directory;

    public SourceFingerprint Fingerprint { get; }

    public IReadOnlyList<RttiDocumentInfo> Documents { get; }

    public static async Task<DirectoryDumpSource> OpenAsync(
        string path,
        DumpReadLimits limits,
        CancellationToken cancellationToken)
    {
        ValidateLimits(limits);
        var root = Path.GetFullPath(path);
        var rawEntries = EnumerateSafely(root, limits).ToArray();
        DumpPath.ValidateNoCollisions(rawEntries.Select(entry => (entry.LogicalPath, entry.IsDirectory)));

        var files = rawEntries.Where(entry => !entry.IsDirectory).ToArray();
        if (files.Sum(entry => entry.Length) > limits.MaxAdvertisedBytes)
        {
            throw new InvalidDataException("Directory exceeds the configured advertised-size limit.");
        }

        var supported = files.Where(entry => DumpPath.IsSupportedDocument(entry.LogicalPath))
            .OrderBy(entry => entry.LogicalPath, StringComparer.Ordinal)
            .ToArray();
        ValidateSupported(supported.Length, supported.Sum(entry => entry.Length), supported.Select(entry => entry.Length), limits);

        var digests = new List<DocumentDigest>(supported.Length);
        foreach (var entry in supported)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var stream = new FileStream(entry.FullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, true);
            digests.Add(await SourceFingerprintBuilder.DigestDocumentAsync(
                entry.LogicalPath, entry.Length, stream, limits.MaxDocumentBytes, cancellationToken).ConfigureAwait(false));
        }

        return new(root, limits, supported, new(null, SourceFingerprintBuilder.ComputeContentHash(digests)));
    }

    public async ValueTask<RttiDocument?> ReadDocumentAsync(
        string logicalPath,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(logicalPath);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_entriesByLogicalPath.TryGetValue(logicalPath, out var entry))
        {
            return null;
        }

        await using var stream = new FileStream(
            entry.FullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        if (stream.Length != entry.Length || stream.Length > _limits.MaxDocumentBytes)
        {
            throw new InvalidDataException($"Entry length changed while reading: {entry.LogicalPath}");
        }

        var bytes = await SourceFingerprintBuilder.ReadBoundedAsync(
            stream,
            _limits.MaxDocumentBytes,
            cancellationToken).ConfigureAwait(false);
        if (bytes.LongLength != entry.Length)
        {
            throw new InvalidDataException($"Entry length changed while reading: {entry.LogicalPath}");
        }

        return new(entry.LogicalPath, bytes);
    }

    public async IAsyncEnumerable<RttiDocument> ReadDocumentsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (var entry in _entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var stream = new FileStream(entry.FullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, true);
            var bytes = await SourceFingerprintBuilder.ReadBoundedAsync(stream, _limits.MaxDocumentBytes, cancellationToken).ConfigureAwait(false);
            if (bytes.LongLength != entry.Length)
            {
                throw new InvalidDataException($"Entry length changed while reading: {entry.LogicalPath}");
            }

            yield return new(entry.LogicalPath, bytes);
        }
    }

    private static IEnumerable<Entry> EnumerateSafely(string root, DumpReadLimits limits)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        var count = 0;
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            foreach (var child in Directory.EnumerateFileSystemEntries(directory))
            {
                count++;
                if (count > limits.MaxArchiveEntries)
                {
                    throw new InvalidDataException("Directory contains too many entries.");
                }

                var attributes = File.GetAttributes(child);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                {
                    throw new InvalidDataException($"Reparse points are not supported: {child}");
                }

                var isDirectory = (attributes & FileAttributes.Directory) != 0;
                var relative = Path.GetRelativePath(root, child);
                var logical = DumpPath.NormalizeAndValidate(relative, isDirectory, limits.MaxLogicalPathLength);
                var length = isDirectory ? 0 : new FileInfo(child).Length;
                yield return new(logical, child, isDirectory, length);
                if (isDirectory)
                {
                    pending.Push(child);
                }
            }
        }
    }

    internal static void ValidateSupported(int count, long total, IEnumerable<long> lengths, DumpReadLimits limits)
    {
        if (count > limits.MaxSupportedDocuments)
        {
            throw new InvalidDataException("Dump contains too many supported JSON documents.");
        }

        if (total > limits.MaxSupportedBytes || lengths.Any(length => length > limits.MaxDocumentBytes))
        {
            throw new InvalidDataException("Supported JSON data exceeds configured limits.");
        }
    }

    internal static void ValidateLimits(DumpReadLimits limits)
    {
        if (limits.MaxArchiveEntries <= 0 || limits.MaxSupportedDocuments <= 0 || limits.MaxDocumentBytes < 0 ||
            limits.MaxSupportedBytes < 0 || limits.MaxAdvertisedBytes < 0 || limits.MaxCompressionRatio <= 0 ||
            limits.MaxLogicalPathLength <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(limits), "All dump read limits must be positive, except byte limits may be zero.");
        }
    }

    private sealed record Entry(string LogicalPath, string FullPath, bool IsDirectory, long Length);
}
