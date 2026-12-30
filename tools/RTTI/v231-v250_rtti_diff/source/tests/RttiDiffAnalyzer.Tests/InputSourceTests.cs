using System.Text;
using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Tests.Support;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class InputSourceTests
{
    [TestMethod]
    public async Task SelectsDirectoryAndZipSourcesAndNormalizesPaths()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "json/classes/Zeta.json", "{\"name\":\"Zeta\"}");
        WriteFile(temp.Path, "json/globals.json", "{\"funcs\":[]}");
        WriteFile(temp.Path, "text/ignored.txt", "ignored");
        var zip = ZipFixtureBuilder.Create(temp.Path,
            ("json\\classes\\Zeta.json", "{\"name\":\"Zeta\"}"),
            ("json\\globals.json", "{\"funcs\":[]}"),
            ("text\\ignored.txt", "ignored"));

        var directorySource = await DumpSourceFactory.OpenAsync(temp.Path, DumpReadLimits.Default, CancellationToken.None);
        var zipSource = await DumpSourceFactory.OpenAsync(zip, DumpReadLimits.Default, CancellationToken.None);

        Assert.AreEqual(DumpSourceKind.Directory, directorySource.SourceKind);
        Assert.AreEqual(DumpSourceKind.Zip, zipSource.SourceKind);
        CollectionAssert.AreEqual(
            new[] { "json/classes/Zeta.json", "json/globals.json" },
            await ReadPathsAsync(zipSource));
        Assert.AreEqual(directorySource.Fingerprint.ContentHash, zipSource.Fingerprint.ContentHash);
        Assert.IsNull(directorySource.Fingerprint.ContainerHash);
        Assert.IsNotNull(zipSource.Fingerprint.ContainerHash);
    }

    [TestMethod]
    public async Task RecognizesOnlyCanonicalJsonRoots()
    {
        using var temp = new TemporaryDirectory();
        var zip = ZipFixtureBuilder.Create(temp.Path,
            ("json/classes/A.json", "{}"),
            ("json/enums/E.json", "{}"),
            ("json/bitfields/B.json", "{}"),
            ("json/globals.json", "{}"),
            ("json/classes/nested/X.json", "{}"),
            ("json/other.json", "{}"),
            ("cpp/A.hpp", "ignored"));

        var source = await DumpSourceFactory.OpenAsync(zip, DumpReadLimits.Default, CancellationToken.None);

        CollectionAssert.AreEqual(
            new[] { "json/bitfields/B.json", "json/classes/A.json", "json/enums/E.json", "json/globals.json" },
            await ReadPathsAsync(source));
    }

    [DataTestMethod]
    [DataRow("/json/classes/A.json")]
    [DataRow("C:/json/classes/A.json")]
    [DataRow("json/./classes/A.json")]
    [DataRow("json/../classes/A.json")]
    [DataRow("json//classes/A.json")]
    public async Task RejectsUnsafeArchivePaths(string unsafePath)
    {
        using var temp = new TemporaryDirectory();
        var zip = ZipFixtureBuilder.Create(temp.Path, (unsafePath, "{}"));

        await Assert.ThrowsExceptionAsync<InvalidDataException>(
            () => DumpSourceFactory.OpenAsync(zip, DumpReadLimits.Default, CancellationToken.None));
    }

    [TestMethod]
    public async Task RejectsPathOverConfiguredLimit()
    {
        using var temp = new TemporaryDirectory();
        var zip = ZipFixtureBuilder.Create(temp.Path, ($"json/classes/{new string('x', 40)}.json", "{}"));
        var limits = DumpReadLimits.Default with { MaxLogicalPathLength = 32 };

        await Assert.ThrowsExceptionAsync<InvalidDataException>(
            () => DumpSourceFactory.OpenAsync(zip, limits, CancellationToken.None));
    }

    [TestMethod]
    public async Task RejectsCaseInsensitiveDuplicateLogicalPaths()
    {
        using var temp = new TemporaryDirectory();
        var zip = ZipFixtureBuilder.Create(temp.Path,
            ("json/classes/A.json", "{}"),
            ("JSON/CLASSES/a.JSON", "{}"));

        await Assert.ThrowsExceptionAsync<InvalidDataException>(
            () => DumpSourceFactory.OpenAsync(zip, DumpReadLimits.Default, CancellationToken.None));
    }

    [TestMethod]
    public async Task RejectsFileDirectoryCollisions()
    {
        using var temp = new TemporaryDirectory();
        var zip = ZipFixtureBuilder.Create(temp.Path,
            ("json/classes", "file"),
            ("json/classes/A.json", "{}"));

        await Assert.ThrowsExceptionAsync<InvalidDataException>(
            () => DumpSourceFactory.OpenAsync(zip, DumpReadLimits.Default, CancellationToken.None));
    }

    [TestMethod]
    public void DefaultLimitsArePinned()
    {
        Assert.AreEqual(100_000, DumpReadLimits.Default.MaxArchiveEntries);
        Assert.AreEqual(50_000, DumpReadLimits.Default.MaxSupportedDocuments);
        Assert.AreEqual(16L * 1024 * 1024, DumpReadLimits.Default.MaxDocumentBytes);
        Assert.AreEqual(1L * 1024 * 1024 * 1024, DumpReadLimits.Default.MaxSupportedBytes);
        Assert.AreEqual(2L * 1024 * 1024 * 1024, DumpReadLimits.Default.MaxAdvertisedBytes);
        Assert.AreEqual(200d, DumpReadLimits.Default.MaxCompressionRatio);
        Assert.AreEqual(1024, DumpReadLimits.Default.MaxLogicalPathLength);
    }

    [TestMethod]
    public async Task AcceptsDocumentExactlyAtLimitAndRejectsOneByteOver()
    {
        using var temp = new TemporaryDirectory();
        var accepted = ZipFixtureBuilder.Create(temp.Path, ("json/globals.json", "1234"));
        var rejected = ZipFixtureBuilder.Create(temp.Path, ("json/globals.json", "12345"));
        var limits = DumpReadLimits.Default with { MaxDocumentBytes = 4 };

        var source = await DumpSourceFactory.OpenAsync(accepted, limits, CancellationToken.None);
        Assert.AreEqual(1, (await ReadPathsAsync(source)).Length);
        await Assert.ThrowsExceptionAsync<InvalidDataException>(
            () => DumpSourceFactory.OpenAsync(rejected, limits, CancellationToken.None));
    }

    [TestMethod]
    public async Task RejectsEntryCountSupportedCountAndAdvertisedTotalLimits()
    {
        using var temp = new TemporaryDirectory();
        var zip = ZipFixtureBuilder.Create(temp.Path,
            ("json/classes/A.json", "{}"),
            ("json/classes/B.json", "{}"));

        await Assert.ThrowsExceptionAsync<InvalidDataException>(() =>
            DumpSourceFactory.OpenAsync(zip, DumpReadLimits.Default with { MaxArchiveEntries = 1 }, CancellationToken.None));
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() =>
            DumpSourceFactory.OpenAsync(zip, DumpReadLimits.Default with { MaxSupportedDocuments = 1 }, CancellationToken.None));
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() =>
            DumpSourceFactory.OpenAsync(zip, DumpReadLimits.Default with { MaxAdvertisedBytes = 3 }, CancellationToken.None));
    }

    [TestMethod]
    public async Task RejectsSupportedTotalAndCompressionRatioLimitsButAllowsEmptyEntry()
    {
        using var temp = new TemporaryDirectory();
        var zip = ZipFixtureBuilder.Create(temp.Path,
            ("json/classes/Empty.json", string.Empty),
            ("json/classes/Large.json", new string('A', 4096)));

        await Assert.ThrowsExceptionAsync<InvalidDataException>(() =>
            DumpSourceFactory.OpenAsync(zip, DumpReadLimits.Default with { MaxSupportedBytes = 4095 }, CancellationToken.None));
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() =>
            DumpSourceFactory.OpenAsync(zip, DumpReadLimits.Default with { MaxCompressionRatio = 1 }, CancellationToken.None));

        var emptyOnly = ZipFixtureBuilder.Create(temp.Path, ("json/classes/Empty.json", string.Empty));
        var source = await DumpSourceFactory.OpenAsync(emptyOnly, DumpReadLimits.Default with { MaxCompressionRatio = 1 }, CancellationToken.None);
        Assert.AreEqual(1, (await ReadPathsAsync(source)).Length);
    }

    [TestMethod]
    public async Task DirectoryAndZipContentHashesIgnoreFilesystemAndArchiveOrdering()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "json/classes/A.json", "alpha");
        WriteFile(temp.Path, "json/enums/E.json", "enum");
        var zip = ZipFixtureBuilder.Create(temp.Path,
            ("json\\enums\\E.json", "enum"),
            ("json\\classes\\A.json", "alpha"));

        var directorySource = await DumpSourceFactory.OpenAsync(temp.Path, DumpReadLimits.Default, CancellationToken.None);
        var zipSource = await DumpSourceFactory.OpenAsync(zip, DumpReadLimits.Default, CancellationToken.None);

        Assert.AreEqual(directorySource.Fingerprint.ContentHash, zipSource.Fingerprint.ContentHash);
    }

    [TestMethod]
    public async Task RejectsUnknownInputKind()
    {
        using var temp = new TemporaryDirectory();
        var textPath = Path.Combine(temp.Path, "dump.txt");
        await File.WriteAllTextAsync(textPath, "not a dump");

        await Assert.ThrowsExceptionAsync<InvalidDataException>(
            () => DumpSourceFactory.OpenAsync(textPath, DumpReadLimits.Default, CancellationToken.None));
    }

    private static async Task<string[]> ReadPathsAsync(IRttiDocumentSource source)
    {
        var paths = new List<string>();
        await foreach (var document in source.ReadDocumentsAsync(CancellationToken.None))
        {
            paths.Add(document.LogicalPath);
            Assert.IsNotNull(document.Utf8Json);
        }

        return [.. paths];
    }

    private static void WriteFile(string root, string relativePath, string content)
    {
        var path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-diff-tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
