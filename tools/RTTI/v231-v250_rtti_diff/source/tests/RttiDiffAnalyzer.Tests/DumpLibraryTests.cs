using System.IO.Compression;
using System.Text;
using RttiDiffAnalyzer.Discovery;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class DumpLibraryTests
{
    [TestMethod]
    public async Task DiscoversValidDirectDirectoriesDirectZipsAndOneNestedDirectoryLevel()
    {
        using var temp = new DiscoveryTemporaryDirectory();
        var direct = Path.Combine(temp.Path, "Direct");
        WriteValidDirectory(direct);
        var zip = Path.Combine(temp.Path, "Archive.zip");
        WriteZip(zip, ValidEntries().Select(entry =>
            (entry.Path, entry.Content.Replace("{}", "{\"version\":1}"))));
        var nested = Path.Combine(temp.Path, "Versions", "Nested");
        WriteValidDirectory(nested);
        File.WriteAllText(Path.Combine(nested, "json", "classes", "A.json"), "{\"version\":3}");
        var nestedZip = Path.Combine(temp.Path, "Archives", "Nested.zip");
        WriteZip(nestedZip, ValidEntries().Select(entry =>
            (entry.Path, entry.Content.Replace("{}", "{\"version\":4}"))));
        var tooDeep = Path.Combine(temp.Path, "Level1", "Level2", "TooDeep");
        WriteValidDirectory(tooDeep);

        var candidates = await DumpLibrary.ScanAsync(temp.Path, CancellationToken.None);

        AssertCandidate(candidates, direct, DumpSourceKind.Directory, 0, DumpCandidateState.Valid);
        AssertCandidate(candidates, zip, DumpSourceKind.Zip, 0, DumpCandidateState.Valid);
        AssertCandidate(candidates, nested, DumpSourceKind.Directory, 1, DumpCandidateState.Valid);
        AssertCandidate(candidates, nestedZip, DumpSourceKind.Zip, 1, DumpCandidateState.Valid);
        Assert.IsFalse(candidates.Any(candidate => string.Equals(candidate.Path, tooDeep, StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public async Task IdenticalContentIsFingerprintDeduplicatedWhileDistinctContentRemainsValid()
    {
        using var temp = new DiscoveryTemporaryDirectory();
        var first = Path.Combine(temp.Path, "A.zip");
        var copy = Path.Combine(temp.Path, "B.zip");
        var distinct = Path.Combine(temp.Path, "C.zip");
        WriteZip(first, ValidEntries());
        File.Copy(first, copy);
        WriteZip(distinct, ValidEntries().Select(entry =>
            (entry.Path, entry.Path.EndsWith("A.json", StringComparison.Ordinal) ? "{\"changed\":true}" : entry.Content)));

        var candidates = await DumpLibrary.ScanAsync(temp.Path, CancellationToken.None);

        var a = AssertCandidate(candidates, first, DumpSourceKind.Zip, 0, DumpCandidateState.Valid);
        var b = AssertCandidate(candidates, copy, DumpSourceKind.Zip, 0, DumpCandidateState.Duplicate);
        var c = AssertCandidate(candidates, distinct, DumpSourceKind.Zip, 0, DumpCandidateState.Valid);
        Assert.AreEqual(a.ContentFingerprint, b.ContentFingerprint);
        Assert.AreNotEqual(a.ContentFingerprint, c.ContentFingerprint);
        StringAssert.Contains(b.Diagnostic!, "Duplicate");
    }

    [TestMethod]
    public async Task MissingRequiredRootsAndUnrelatedZipRemainVisibleAsInvalid()
    {
        using var temp = new DiscoveryTemporaryDirectory();
        var incomplete = Path.Combine(temp.Path, "Incomplete");
        Directory.CreateDirectory(Path.Combine(incomplete, "json", "classes"));
        File.WriteAllText(Path.Combine(incomplete, "json", "classes", "A.json"), "{}");
        var unrelated = Path.Combine(temp.Path, "Unrelated.zip");
        WriteZip(unrelated, [("readme.txt", "hello")]);

        var candidates = await DumpLibrary.ScanAsync(temp.Path, CancellationToken.None);

        var directoryCandidate = AssertCandidate(candidates, incomplete, DumpSourceKind.Directory, 0, DumpCandidateState.Invalid);
        StringAssert.Contains(directoryCandidate.Diagnostic!, "globals.json");
        var zipCandidate = AssertCandidate(candidates, unrelated, DumpSourceKind.Zip, 0, DumpCandidateState.Invalid);
        Assert.IsFalse(string.IsNullOrWhiteSpace(zipCandidate.Diagnostic));
    }

    [TestMethod]
    public async Task UnsafeAndDuplicateZipEntriesBecomeInvalidWithoutEscapingRoot()
    {
        using var temp = new DiscoveryTemporaryDirectory();
        var archive = Path.Combine(temp.Path, "Unsafe.zip");
        WriteZip(archive,
        [
            ("json/classes/A.json", "{}"),
            ("JSON/CLASSES/a.JSON", "{}"),
            ("json/enums/E.json", "{}"),
            ("json/bitfields/B.json", "{}"),
            ("json/globals.json", "{}"),
        ]);
        var traversal = Path.Combine(temp.Path, "Traversal.zip");
        WriteZip(traversal, [("../outside.json", "{}")]);

        var candidates = await DumpLibrary.ScanAsync(temp.Path, CancellationToken.None);

        var candidate = AssertCandidate(candidates, archive, DumpSourceKind.Zip, 0, DumpCandidateState.Invalid);
        StringAssert.Contains(candidate.Diagnostic!, "Duplicate");
        var traversalCandidate = AssertCandidate(candidates, traversal, DumpSourceKind.Zip, 0, DumpCandidateState.Invalid);
        StringAssert.Contains(traversalCandidate.Diagnostic!, "Unsafe");
        Assert.IsFalse(File.Exists(Path.Combine(temp.Path, "A.json")));
    }

    [TestMethod]
    public async Task TruncatedAndCopyLockedArchivesAreIsolatedAsRefreshableInvalidCandidates()
    {
        using var temp = new DiscoveryTemporaryDirectory();
        var truncated = Path.Combine(temp.Path, "Truncated.zip");
        await File.WriteAllBytesAsync(truncated, [0x50, 0x4b, 0x03]);
        var locked = Path.Combine(temp.Path, "Locked.zip");
        WriteZip(locked, ValidEntries());
        await using var lockStream = new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var candidates = await DumpLibrary.ScanAsync(temp.Path, CancellationToken.None);

        AssertCandidate(candidates, truncated, DumpSourceKind.Zip, 0, DumpCandidateState.Invalid);
        AssertCandidate(candidates, locked, DumpSourceKind.Zip, 0, DumpCandidateState.Invalid);
    }

    [TestMethod]
    public async Task ResultsAreDeterministicAndDoNotRetainArchiveHandles()
    {
        using var temp = new DiscoveryTemporaryDirectory();
        var zulu = Path.Combine(temp.Path, "zulu.zip");
        var alpha = Path.Combine(temp.Path, "Alpha.zip");
        WriteZip(zulu, ValidEntries());
        WriteZip(alpha, ValidEntries());

        var candidates = await DumpLibrary.ScanAsync(temp.Path, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { "Alpha.zip", "zulu.zip" }, candidates.Select(candidate => candidate.DisplayName).ToArray());
        File.Delete(alpha);
        File.Delete(zulu);
        Assert.IsFalse(File.Exists(alpha));
        Assert.IsFalse(File.Exists(zulu));
    }

    [TestMethod]
    public async Task MissingLibraryRootAndCancellationAreExplicit()
    {
        using var temp = new DiscoveryTemporaryDirectory();
        Directory.Delete(temp.Path);
        await Assert.ThrowsExceptionAsync<DirectoryNotFoundException>(
            () => DumpLibrary.ScanAsync(temp.Path, CancellationToken.None));
        Directory.CreateDirectory(temp.Path);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(
            () => DumpLibrary.ScanAsync(temp.Path, cancellation.Token));
    }

    private static DumpCandidate AssertCandidate(
        IReadOnlyList<DumpCandidate> candidates,
        string path,
        DumpSourceKind kind,
        int depth,
        DumpCandidateState state)
    {
        var candidate = candidates.Single(item => string.Equals(item.Path, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase));
        Assert.AreEqual(kind, candidate.SourceKind);
        Assert.AreEqual(depth, candidate.DiscoveryDepth);
        Assert.AreEqual(state, candidate.State);
        return candidate;
    }

    private static (string Path, string Content)[] ValidEntries() =>
    [
        ("json/classes/A.json", "{}"),
        ("json/enums/E.json", "{}"),
        ("json/bitfields/B.json", "{}"),
        ("json/globals.json", "{}"),
    ];

    private static void WriteValidDirectory(string root)
    {
        foreach (var (relativePath, content) in ValidEntries())
        {
            var path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content, new UTF8Encoding(false));
        }
    }

    private static void WriteZip(string path, IEnumerable<(string Path, string Content)> entries)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (entryPath, content) in entries)
        {
            var entry = archive.CreateEntry(entryPath);
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
            writer.Write(content);
        }
    }

    private sealed class DiscoveryTemporaryDirectory : IDisposable
    {
        public DiscoveryTemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-discovery-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path)) Directory.Delete(Path, recursive: true);
        }
    }
}
