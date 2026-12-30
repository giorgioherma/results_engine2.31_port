using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace RttiDiffAnalyzer.Input;

internal static class SourceFingerprintBuilder
{
    internal static async Task<DocumentDigest> DigestDocumentAsync(
        string logicalPath,
        long advertisedLength,
        Stream stream,
        long maxBytes,
        CancellationToken cancellationToken)
    {
        var bytes = await ReadBoundedAsync(stream, maxBytes, cancellationToken).ConfigureAwait(false);
        if (bytes.LongLength != advertisedLength)
        {
            throw new InvalidDataException($"Entry length changed while reading: {logicalPath}");
        }

        return new(logicalPath, bytes.LongLength, ToLowerHex(SHA256.HashData(bytes)));
    }

    internal static string ComputeContentHash(IEnumerable<DocumentDigest> documents)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var document in documents.OrderBy(item => item.LogicalPath, StringComparer.Ordinal))
        {
            Append(hash, document.LogicalPath);
            hash.AppendData([0]);
            Append(hash, document.Length.ToString(CultureInfo.InvariantCulture));
            hash.AppendData([0]);
            Append(hash, document.Sha256);
            hash.AppendData([(byte)'\n']);
        }

        return ToLowerHex(hash.GetHashAndReset());
    }

    internal static async Task<string> ComputeFileHashAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, true);
        using var hash = SHA256.Create();
        var digest = await hash.ComputeHashAsync(stream, cancellationToken).ConfigureAwait(false);
        return ToLowerHex(digest);
    }

    internal static async Task<byte[]> ReadBoundedAsync(Stream stream, long maxBytes, CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream();
        var buffer = new byte[64 * 1024];
        long total = 0;
        while (true)
        {
            var read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            total += read;
            if (total > maxBytes)
            {
                throw new InvalidDataException($"Document exceeds the configured limit of {maxBytes} bytes.");
            }

            memory.Write(buffer, 0, read);
        }

        return memory.ToArray();
    }

    private static void Append(IncrementalHash hash, string value) =>
        hash.AppendData(Encoding.UTF8.GetBytes(value));

    private static string ToLowerHex(byte[] bytes) => Convert.ToHexString(bytes).ToLowerInvariant();
}
