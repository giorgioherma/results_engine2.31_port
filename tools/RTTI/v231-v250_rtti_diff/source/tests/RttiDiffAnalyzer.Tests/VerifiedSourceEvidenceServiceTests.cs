using System.Text;
using System.Text.Json;
using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.SourceEvidence;
using RttiDiffAnalyzer.Tests.Support;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class VerifiedSourceEvidenceServiceTests
{
    [TestMethod]
    public async Task EquivalentDirectoryAndZipFingerprintsResolveWithoutExposingPhysicalPaths()
    {
        using var temp = new TemporaryDirectory();
        const string json = "{\"name\":\"Vehicle\",\"flags\":0,\"props\":[{\"type\":\"Float\",\"name\":\"speed\",\"flags\":0}],\"funcs\":[]}";
        var directory = CreateDumpDirectory(temp.Path, "directory", ("json/classes/Vehicle.json", json));
        var zip = ZipFixtureBuilder.Create(temp.Path, ("json/classes/Vehicle.json", json));
        var expected = await IdentityAsync(directory);
        var service = new VerifiedSourceEvidenceService(DumpReadLimits.Default);
        var request = Request(expected, Change(), SourceEvidenceSide.New, [zip, directory]);

        var first = await service.ResolveAsync(request, CancellationToken.None);
        var second = await service.ResolveAsync(request with { CandidatePaths = [directory, zip] }, CancellationToken.None);

        Assert.AreEqual(SourceLocationState.Exact, first.State);
        Assert.AreEqual(first.State, second.State);
        Assert.AreEqual(first.LogicalPath, second.LogicalPath);
        Assert.AreEqual(first.Range, second.Range);
        Assert.AreEqual(first.ActualContentHash, second.ActualContentHash);
        CollectionAssert.AreEqual(first.Utf8Json, second.Utf8Json);
        Assert.AreEqual(expected.ContentHash, first.ActualContentHash);
        Assert.IsNotNull(first.Utf8Json);
        Assert.AreEqual(json, Encoding.UTF8.GetString(first.Utf8Json));
        Assert.IsFalse(JsonSerializer.Serialize(first).Contains(temp.Path, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task ExplicitMismatchedSourceIsRejectedEvenWhenAnotherCandidateMatches()
    {
        using var temp = new TemporaryDirectory();
        var expectedPath = CreateDumpDirectory(temp.Path, "expected", ("json/classes/Vehicle.json", ClassJson("Float")));
        var changedPath = CreateDumpDirectory(temp.Path, "changed", ("json/classes/Vehicle.json", ClassJson("Int32")));
        var expected = await IdentityAsync(expectedPath);
        var changed = await DumpSourceFactory.OpenAsync(changedPath, DumpReadLimits.Default, CancellationToken.None);
        var service = new VerifiedSourceEvidenceService(DumpReadLimits.Default);

        var result = await service.ResolveAsync(
            Request(expected, Change(), SourceEvidenceSide.New, [expectedPath]) with { ExplicitPath = changedPath },
            CancellationToken.None);

        Assert.AreEqual(SourceLocationState.SourceChanged, result.State);
        Assert.AreEqual(expected.ContentHash, result.ExpectedContentHash);
        Assert.AreEqual(changed.Fingerprint.ContentHash, result.ActualContentHash);
        Assert.IsNull(result.Utf8Json);
        Assert.IsFalse((result.Diagnostic ?? string.Empty).Contains(temp.Path, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task MissingCandidatesReturnStructuredUnavailableStateWithoutPhysicalPath()
    {
        using var temp = new TemporaryDirectory();
        var expectedPath = CreateDumpDirectory(temp.Path, "expected", ("json/classes/Vehicle.json", ClassJson("Float")));
        var expected = await IdentityAsync(expectedPath);
        var missing = Path.Combine(temp.Path, "does-not-exist");
        var service = new VerifiedSourceEvidenceService(DumpReadLimits.Default);

        var result = await service.ResolveAsync(
            Request(expected, Change(), SourceEvidenceSide.New, [missing]),
            CancellationToken.None);

        Assert.AreEqual(SourceLocationState.SourceUnavailable, result.State);
        Assert.IsNull(result.Utf8Json);
        Assert.IsFalse((result.Diagnostic ?? string.Empty).Contains(temp.Path, StringComparison.OrdinalIgnoreCase));
    }

    [DataTestMethod]
    [DataRow(ChangeKind.Added, SourceEvidenceSide.Old)]
    [DataRow(ChangeKind.Removed, SourceEvidenceSide.New)]
    public async Task AbsentChangeSideReturnsMissingSideWithoutOpeningCandidates(
        ChangeKind changeKind,
        SourceEvidenceSide side)
    {
        var expected = new InputIdentity("safe", null, false, DumpSourceKind.Directory, null, new string('a', 64), "1");
        var service = new VerifiedSourceEvidenceService(DumpReadLimits.Default);

        var result = await service.ResolveAsync(
            Request(expected, Change(changeKind), side, ["this-path-must-not-be-opened"]),
            CancellationToken.None);

        Assert.AreEqual(SourceLocationState.MissingSide, result.State);
        Assert.IsNull(result.Utf8Json);
        Assert.IsNull(result.ActualContentHash);
    }

    [TestMethod]
    public async Task CancellationIsPropagatedWithoutPublishingPartialEvidence()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var expected = new InputIdentity("safe", null, false, DumpSourceKind.Directory, null, new string('a', 64), "1");
        var service = new VerifiedSourceEvidenceService(DumpReadLimits.Default);

        await Assert.ThrowsExceptionAsync<OperationCanceledException>(async () =>
            await service.ResolveAsync(
                Request(expected, Change(), SourceEvidenceSide.New, ["unused"]),
                cancellation.Token));
    }

    [TestMethod]
    public async Task ResultContainsOnlyTheSelectedVerifiedDocumentBytes()
    {
        using var temp = new TemporaryDirectory();
        var directory = CreateDumpDirectory(
            temp.Path,
            "dump",
            ("json/classes/Vehicle.json", ClassJson("Float")),
            ("json/classes/Secret.json", "{\"name\":\"Secret\",\"flags\":0,\"props\":[],\"funcs\":[],\"marker\":\"DO-NOT-RETURN\"}"));
        var expected = await IdentityAsync(directory);
        var service = new VerifiedSourceEvidenceService(DumpReadLimits.Default);

        var result = await service.ResolveAsync(
            Request(expected, Change(), SourceEvidenceSide.New, [directory]),
            CancellationToken.None);

        Assert.AreEqual(SourceLocationState.Exact, result.State);
        var returned = Encoding.UTF8.GetString(result.Utf8Json!);
        StringAssert.Contains(returned, "Vehicle");
        Assert.IsFalse(returned.Contains("DO-NOT-RETURN", StringComparison.Ordinal));
    }

    [TestMethod]
    public async Task ExactFragmentIsUtf8BoundedAndReportsTruncationWithoutLeakingTheWholeDocument()
    {
        using var temp = new TemporaryDirectory();
        var largeValue = new string('é', 200);
        var json = $"{{\"name\":\"Vehicle\",\"flags\":0,\"props\":[{{\"type\":\"String\",\"name\":\"speed\",\"group\":\"{largeValue}\",\"flags\":0}}],\"funcs\":[]}}";
        var directory = CreateDumpDirectory(temp.Path, "dump", ("json/classes/Vehicle.json", json));
        var expected = await IdentityAsync(directory);
        var service = new VerifiedSourceEvidenceService(DumpReadLimits.Default);

        var fragment = await service.ResolveFragmentAsync(
            Request(expected, Change(), SourceEvidenceSide.New, [directory]),
            96,
            CancellationToken.None);

        Assert.AreEqual(SourceLocationState.Exact, fragment.State);
        Assert.IsTrue(fragment.Truncated);
        Assert.IsTrue(fragment.OriginalByteCount > fragment.EmittedByteCount);
        Assert.IsTrue(fragment.EmittedByteCount <= 96);
        Assert.AreEqual(fragment.EmittedByteCount, Encoding.UTF8.GetByteCount(fragment.Content!));
        Assert.IsTrue(fragment.Limitations.Any(item => item.Contains("truncated", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public async Task NonExactLocationNeverEmitsFragmentContent()
    {
        using var temp = new TemporaryDirectory();
        var directory = CreateDumpDirectory(temp.Path, "dump", ("json/classes/Vehicle.json", "{\"name\":\"Vehicle\",\"flags\":0,\"props\":[],\"funcs\":[]}"));
        var expected = await IdentityAsync(directory);
        var service = new VerifiedSourceEvidenceService(DumpReadLimits.Default);

        var fragment = await service.ResolveFragmentAsync(
            Request(expected, Change(), SourceEvidenceSide.New, [directory]),
            1024,
            CancellationToken.None);

        Assert.AreEqual(SourceLocationState.DocumentOnly, fragment.State);
        Assert.IsNull(fragment.Content);
        Assert.AreEqual(0, fragment.EmittedByteCount);
        Assert.IsTrue(fragment.Limitations.Count > 0);
    }

    private static SourceEvidenceRequest Request(
        InputIdentity expected,
        ClassifiedChange change,
        SourceEvidenceSide side,
        IReadOnlyList<string> paths) => new(expected, change, side, paths, null);

    private static ClassifiedChange Change(ChangeKind kind = ChangeKind.Modified) => new(
        "change-id",
        "class:Vehicle/property:speed",
        RttiEntityKind.Property,
        kind,
        ChangeSeverity.ReviewRequired,
        ChangeConfidence.High,
        "RULE",
        "Rationale",
        [],
        []);

    private static string ClassJson(string propertyType) =>
        $"{{\"name\":\"Vehicle\",\"flags\":0,\"props\":[{{\"type\":\"{propertyType}\",\"name\":\"speed\",\"flags\":0}}],\"funcs\":[]}}";

    private static async Task<InputIdentity> IdentityAsync(string path)
    {
        var source = await DumpSourceFactory.OpenAsync(path, DumpReadLimits.Default, CancellationToken.None);
        return new(
            source.DisplayName,
            null,
            false,
            source.SourceKind,
            source.Fingerprint.ContainerHash,
            source.Fingerprint.ContentHash,
            "1");
    }

    private static string CreateDumpDirectory(
        string root,
        string name,
        params (string Path, string Content)[] entries)
    {
        var directory = Path.Combine(root, name);
        foreach (var (relativePath, content) in entries)
        {
            var path = Path.Combine(directory, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content, new UTF8Encoding(false));
        }

        return directory;
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-evidence-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
