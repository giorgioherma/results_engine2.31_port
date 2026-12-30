using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Tests.Support;

internal static class DumpFixtureBuilder
{
    public static Task<IRttiDocumentSource> OpenFixtureAsync(string fixtureName) =>
        DumpSourceFactory.OpenAsync(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", fixtureName),
            DumpReadLimits.Default,
            CancellationToken.None);

    public static IRttiDocumentSource FromDocuments(params (string Path, string Json)[] documents) =>
        new MemorySource(documents.Select(item => new RttiDocument(item.Path, Encoding.UTF8.GetBytes(item.Json))).ToArray());

    private sealed class MemorySource(IReadOnlyList<RttiDocument> documents) : IRttiDocumentSource
    {
        private readonly IReadOnlyDictionary<string, RttiDocument> _documentsByPath =
            documents.GroupBy(document => document.LogicalPath, StringComparer.Ordinal)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        public string DisplayName => "memory-fixture";

        public DumpSourceKind SourceKind => DumpSourceKind.Directory;

        public SourceFingerprint Fingerprint { get; } = new(null, Convert.ToHexString(SHA256.HashData([1, 2, 3])).ToLowerInvariant());

        public IReadOnlyList<RttiDocumentInfo> Documents { get; } = Array.AsReadOnly(documents
            .Select(document => new RttiDocumentInfo(document.LogicalPath, document.Utf8Json.LongLength))
            .ToArray());

        public ValueTask<RttiDocument?> ReadDocumentAsync(string logicalPath, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(logicalPath);
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(_documentsByPath.TryGetValue(logicalPath, out var document) ? document : null);
        }

        public async IAsyncEnumerable<RttiDocument> ReadDocumentsAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var document in documents)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return document;
                await Task.Yield();
            }
        }
    }
}
