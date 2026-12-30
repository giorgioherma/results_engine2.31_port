using System.Text;
using RttiDiffAnalyzer.Reporting;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ReportSetPublisherTests
{
    [TestMethod]
    public async Task PublishesReportsAndManifestAsOneSet()
    {
        using var temp = new TemporaryDirectory();
        var output = Path.Combine(temp.Path, "report");

        await ReportSetPublisher.PublishAsync(
            output,
            false,
            [new TextWriter("first.txt", "first"), new TextWriter("second.txt", "second")],
            new ManifestWriter(),
            ReportTestData.Context(),
            CancellationToken.None);

        Assert.AreEqual("first", await File.ReadAllTextAsync(Path.Combine(output, "first.txt")));
        Assert.IsTrue(File.Exists(Path.Combine(output, "rtti-diff-manifest.json")));
        Assert.AreEqual(3, Directory.GetFiles(output).Length);
        AssertNoTransactionDirectories(temp.Path);
    }

    [TestMethod]
    public async Task RefusesExistingOutputUnlessOverwriteIsExplicit()
    {
        using var temp = new TemporaryDirectory();
        var output = Path.Combine(temp.Path, "report");
        Directory.CreateDirectory(output);
        await File.WriteAllTextAsync(Path.Combine(output, "old.txt"), "old");

        await Assert.ThrowsExceptionAsync<IOException>(() => ReportSetPublisher.PublishAsync(
            output, false, [new TextWriter("new.txt", "new")], new ManifestWriter(), ReportTestData.Context(), CancellationToken.None));

        Assert.AreEqual("old", await File.ReadAllTextAsync(Path.Combine(output, "old.txt")));

        await ReportSetPublisher.PublishAsync(
            output, true, [new TextWriter("new.txt", "new")], new ManifestWriter(), ReportTestData.Context(), CancellationToken.None);
        Assert.IsFalse(File.Exists(Path.Combine(output, "old.txt")));
        Assert.AreEqual("new", await File.ReadAllTextAsync(Path.Combine(output, "new.txt")));
        AssertNoTransactionDirectories(temp.Path);
    }

    [TestMethod]
    public async Task WriterFailureLeavesNoPartialReportOrStagingDirectory()
    {
        using var temp = new TemporaryDirectory();
        var output = Path.Combine(temp.Path, "report");

        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => ReportSetPublisher.PublishAsync(
            output, false, [new ThrowingWriter()], new ManifestWriter(), ReportTestData.Context(), CancellationToken.None));

        Assert.IsFalse(Directory.Exists(output));
        AssertNoTransactionDirectories(temp.Path);
    }

    [TestMethod]
    public async Task PromotionFailureRestoresPreviousReportSet()
    {
        using var temp = new TemporaryDirectory();
        var output = Path.Combine(temp.Path, "report");
        Directory.CreateDirectory(output);
        await File.WriteAllTextAsync(Path.Combine(output, "old.txt"), "old");
        var operations = new FailPromotionFileOperations();
        var publisher = new ReportSetPublisher(operations);

        await Assert.ThrowsExceptionAsync<IOException>(() => publisher.PublishWithOperationsAsync(
            output, true, [new TextWriter("new.txt", "new")], new ManifestWriter(), ReportTestData.Context(), CancellationToken.None));

        Assert.AreEqual("old", await File.ReadAllTextAsync(Path.Combine(output, "old.txt")));
        Assert.IsFalse(File.Exists(Path.Combine(output, "new.txt")));
        AssertNoTransactionDirectories(temp.Path);
    }

    [TestMethod]
    public async Task NavigationIsPublishedAtomicallyAndHasVerifiedManifestHash()
    {
        using var temp = new TemporaryDirectory();
        var output = Path.Combine(temp.Path, "report");
        await ReportSetPublisher.PublishAsync(output, false,
            [new JsonReportWriter(), new NavigationReportWriter()], new ManifestWriter(),
            ReportTestData.Context(), CancellationToken.None);
        var bytes = await File.ReadAllBytesAsync(Path.Combine(output, "rtti-diff-navigation.json"));
        using var manifest = System.Text.Json.JsonDocument.Parse(
            await File.ReadAllBytesAsync(Path.Combine(output, "rtti-diff-manifest.json")));
        var artifact = manifest.RootElement.GetProperty("artifacts").EnumerateArray()
            .Single(item => item.GetProperty("fileName").GetString() == "rtti-diff-navigation.json");
        Assert.AreEqual(bytes.LongLength, artifact.GetProperty("byteLength").GetInt64());
        Assert.AreEqual(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant(),
            artifact.GetProperty("sha256").GetString());
        AssertNoTransactionDirectories(temp.Path);
    }

    [TestMethod]
    public async Task FailureAfterNavigationDoesNotReplaceExistingReport()
    {
        using var temp = new TemporaryDirectory();
        var output = Path.Combine(temp.Path, "report");
        Directory.CreateDirectory(output);
        await File.WriteAllTextAsync(Path.Combine(output, "old.txt"), "old");
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() =>
            ReportSetPublisher.PublishAsync(output, true, [new NavigationReportWriter(), new ThrowingWriter()],
                new ManifestWriter(), ReportTestData.Context(), CancellationToken.None));
        Assert.AreEqual("old", await File.ReadAllTextAsync(Path.Combine(output, "old.txt")));
        Assert.IsFalse(File.Exists(Path.Combine(output, "rtti-diff-navigation.json")));
        AssertNoTransactionDirectories(temp.Path);
    }
    [TestMethod]
    public async Task LegacySetsWithoutNavigationRemainReadable()
    {
        using var temp = new TemporaryDirectory();
        var output = Path.Combine(temp.Path, "legacy");
        await ReportSetPublisher.PublishAsync(output, false, [new JsonReportWriter()],
            new ManifestWriter(), ReportTestData.Context(), CancellationToken.None);
        var report = await new RttiDiffAnalyzer.Reports.CanonicalReportReader()
            .ReadAsync(output, CancellationToken.None);
        Assert.AreEqual("change-test", report.Changes.Single().Id);
        Assert.IsFalse(File.Exists(Path.Combine(output, "rtti-diff-navigation.json")));
    }

    [TestMethod]
    public async Task NavigationTamperingInvalidatesTheWholePublishedSet()
    {
        using var temp = new TemporaryDirectory();
        var output = Path.Combine(temp.Path, "report");
        await ReportSetPublisher.PublishAsync(output, false,
            [new JsonReportWriter(), new NavigationReportWriter()], new ManifestWriter(),
            ReportTestData.Context(), CancellationToken.None);
        var reader = new RttiDiffAnalyzer.Reports.CanonicalReportReader();
        Assert.AreEqual(1, (await reader.ReadAsync(output, CancellationToken.None)).Changes.Count);
        var navigation = Path.Combine(output, "rtti-diff-navigation.json");
        var bytes = await File.ReadAllBytesAsync(navigation);
        bytes[^1] ^= 1;
        await File.WriteAllBytesAsync(navigation, bytes);
        var descriptor = (await RttiDiffAnalyzer.Reports.ReportCatalog.ScanAsync(temp.Path, CancellationToken.None)).Single();
        Assert.AreEqual(RttiDiffAnalyzer.Reports.ReportIntegrityState.Corrupt, descriptor.State);
        StringAssert.Contains(string.Join(" ", descriptor.Diagnostics), "SHA-256");
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() => reader.ReadAsync(output, CancellationToken.None));
    }
    private static void AssertNoTransactionDirectories(string parent) =>
        Assert.AreEqual(0, Directory.GetDirectories(parent).Count(path =>
            Path.GetFileName(path).Contains(".staging-", StringComparison.Ordinal) ||
            Path.GetFileName(path).Contains(".backup-", StringComparison.Ordinal)));

    private sealed class TextWriter(string fileName, string content) : IReportWriter
    {
        public string FileName => fileName;

        public async Task WriteAsync(Stream destination, ReportContext context, CancellationToken cancellationToken)
        {
            var bytes = Encoding.UTF8.GetBytes(content);
            await destination.WriteAsync(bytes, cancellationToken);
        }
    }

    private sealed class ThrowingWriter : IReportWriter
    {
        public string FileName => "broken.txt";

        public Task WriteAsync(Stream destination, ReportContext context, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("synthetic writer failure");
    }

    private sealed class FailPromotionFileOperations : IReportFileOperations
    {
        private int _moveCount;

        public bool DirectoryExists(string path) => Directory.Exists(path);

        public void CreateDirectory(string path) => Directory.CreateDirectory(path);

        public void DeleteDirectory(string path, bool recursive) => Directory.Delete(path, recursive);

        public void MoveDirectory(string source, string destination)
        {
            _moveCount++;
            if (_moveCount == 2)
            {
                throw new IOException("synthetic promotion failure");
            }

            Directory.Move(source, destination);
        }
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-report-tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, true);
    }
}
