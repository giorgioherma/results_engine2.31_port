using System.Text;
using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Tests.Support;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class SourceDocumentCatalogTests
{
    [TestMethod]
    public async Task CatalogAndTargetedReadsHaveDirectoryZipParityAndOrdinalIdentity()
    {
        using var temp = new TemporaryDirectory();
        var dump = Path.Combine(temp.Path, "dump");
        WriteFile(dump, "json/classes/Zeta.json", "{\"name\":\"Zeta\"}");
        WriteFile(dump, "json/globals.json", "{\"funcs\":[]}");
        var zip = ZipFixtureBuilder.Create(temp.Path,
            ("json/classes/Zeta.json", "{\"name\":\"Zeta\"}"),
            ("json/globals.json", "{\"funcs\":[]}"));

        var directorySource = await DumpSourceFactory.OpenAsync(dump, DumpReadLimits.Default, CancellationToken.None);
        var zipSource = await DumpSourceFactory.OpenAsync(zip, DumpReadLimits.Default, CancellationToken.None);
        var expected = new[]
        {
            new RttiDocumentInfo("json/classes/Zeta.json", 15),
            new RttiDocumentInfo("json/globals.json", 12),
        };

        CollectionAssert.AreEqual(expected, directorySource.Documents.ToArray());
        CollectionAssert.AreEqual(expected, zipSource.Documents.ToArray());

        var directoryDocument = await directorySource.ReadDocumentAsync("json/classes/Zeta.json", CancellationToken.None);
        var zipDocument = await zipSource.ReadDocumentAsync("json/classes/Zeta.json", CancellationToken.None);
        Assert.IsNotNull(directoryDocument);
        Assert.IsNotNull(zipDocument);
        CollectionAssert.AreEqual(directoryDocument.Utf8Json, zipDocument.Utf8Json);
        Assert.IsNull(await directorySource.ReadDocumentAsync("json/classes/Missing.json", CancellationToken.None));
        Assert.IsNull(await zipSource.ReadDocumentAsync("JSON/CLASSES/ZETA.JSON", CancellationToken.None));
    }

    [TestMethod]
    public async Task DirectoryTargetedReadDoesNotMaterializeUnrequestedDocuments()
    {
        using var temp = new TemporaryDirectory();
        WriteFile(temp.Path, "json/classes/Target.json", "target");
        WriteFile(temp.Path, "json/classes/Unrequested.json", "unused");
        var source = await DumpSourceFactory.OpenAsync(temp.Path, DumpReadLimits.Default, CancellationToken.None);
        File.Delete(Path.Combine(temp.Path, "json", "classes", "Unrequested.json"));

        var target = await source.ReadDocumentAsync("json/classes/Target.json", CancellationToken.None);

        Assert.IsNotNull(target);
        Assert.AreEqual("target", Encoding.UTF8.GetString(target.Utf8Json));
    }

    [TestMethod]
    public async Task TargetedDirectoryReadRechecksTheBoundAndOriginalLength()
    {
        using var temp = new TemporaryDirectory();
        var path = WriteFile(temp.Path, "json/globals.json", "1234");
        var limits = DumpReadLimits.Default with { MaxDocumentBytes = 4 };
        var source = await DumpSourceFactory.OpenAsync(temp.Path, limits, CancellationToken.None);
        await File.WriteAllTextAsync(path, "12345", new UTF8Encoding(false));

        await Assert.ThrowsExceptionAsync<InvalidDataException>(async () =>
            await source.ReadDocumentAsync("json/globals.json", CancellationToken.None));
    }

    [TestMethod]
    public async Task ZipTargetedReadReleasesHandlesAfterCancellationLockFailureAndSuccess()
    {
        using var temp = new TemporaryDirectory();
        var zip = ZipFixtureBuilder.Create(temp.Path, ("json/globals.json", "{\"funcs\":[]}"));
        var source = await DumpSourceFactory.OpenAsync(zip, DumpReadLimits.Default, CancellationToken.None);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
            await source.ReadDocumentAsync("json/globals.json", cancellation.Token));
        AssertCanMoveRoundTrip(zip);

        using (var locked = new FileStream(zip, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            await Assert.ThrowsExceptionAsync<IOException>(async () =>
                await source.ReadDocumentAsync("json/globals.json", CancellationToken.None));
        }

        var retry = await source.ReadDocumentAsync("json/globals.json", CancellationToken.None);
        Assert.IsNotNull(retry);
        AssertCanMoveRoundTrip(zip);
    }

    [TestMethod]
    public async Task ReplacedZipFailsTruthfullyThenOriginalArchiveCanBeRetriedWithoutExtraction()
    {
        using var temp = new TemporaryDirectory();
        var zip = ZipFixtureBuilder.Create(temp.Path, ("json/globals.json", "original"));
        var source = await DumpSourceFactory.OpenAsync(zip, DumpReadLimits.Default, CancellationToken.None);
        var backup = $"{zip}.backup";
        File.Move(zip, backup);
        var replacement = ZipFixtureBuilder.Create(temp.Path, ("json/globals.json", "replacement-is-longer"));
        File.Move(replacement, zip);

        await Assert.ThrowsExceptionAsync<InvalidDataException>(async () =>
            await source.ReadDocumentAsync("json/globals.json", CancellationToken.None));

        File.Delete(zip);
        File.Move(backup, zip);
        var retry = await source.ReadDocumentAsync("json/globals.json", CancellationToken.None);
        Assert.IsNotNull(retry);
        Assert.AreEqual("original", Encoding.UTF8.GetString(retry.Utf8Json));
        Assert.AreEqual(1, Directory.EnumerateFiles(temp.Path, "*.zip", SearchOption.TopDirectoryOnly).Count());
        Assert.IsFalse(Directory.EnumerateDirectories(temp.Path).Any());
    }

    private static string WriteFile(string root, string relativePath, string content)
    {
        var path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
        return path;
    }

    private static void AssertCanMoveRoundTrip(string path)
    {
        var moved = $"{path}.moved";
        File.Move(path, moved);
        File.Move(moved, path);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-source-catalog-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
