using System.Text;
using System.Text.Json;
using RttiDiffAnalyzer.Context;
using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Reports;
using RttiDiffAnalyzer.SourceEvidence;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ContextEvidenceBuilderTests
{
    [TestMethod]
    public async Task OnlyExactFingerprintVerifiedEvidenceEmitsContent()
    {
        using var temp = new TemporaryDirectory();
        using var fixture = new ReportFixture();
        var exactDump = CreateDump(temp.Path, "exact", ClassJson("Float"));
        var changedDump = CreateDump(temp.Path, "changed", ClassJson("Int32"));
        var identity = await IdentityAsync(exactDump);
        var change = Change("change-one");
        var report = await ReportAsync(fixture, identity, change);
        var service = new VerifiedSourceEvidenceService(DumpReadLimits.Default);

        var selection = await new ContextEvidenceBuilder().BuildAsync(report, [change.Id],
            (item, side, token) => service.ResolveFragmentAsync(
                new(identity, item, side, side == SourceEvidenceSide.Old ? [exactDump] : [changedDump], null),
                ContextPackWriter.MaximumFragmentBytes, token), CancellationToken.None);
        var bytes = await WriteAsync(report, selection);

        using var document = JsonDocument.Parse(bytes);
        var fragments = document.RootElement.GetProperty("changes")[0].GetProperty("fragments");
        Assert.IsTrue(fragments.GetProperty("old").GetProperty("available").GetBoolean());
        StringAssert.Contains(fragments.GetProperty("old").GetProperty("content").GetString()!, "speed");
        Assert.IsFalse(fragments.GetProperty("new").GetProperty("available").GetBoolean());
        StringAssert.Contains(fragments.GetProperty("new").GetProperty("reason").GetString()!, "SourceChanged");
    }

    [TestMethod]
    public async Task FragmentAndPackBoundsRemainEnforcedAndHostileAbsolutePathsAreRedacted()
    {
        using var temp = new TemporaryDirectory();
        using var fixture = new ReportFixture();
        var hostile = @"C:\private\secret.json";
        var dump = CreateDump(temp.Path, "large", ClassJson("String", new string('é', 40_000) + hostile));
        var identity = await IdentityAsync(dump);
        var change = Change("change-large");
        var report = await ReportAsync(fixture, identity, change);
        var service = new VerifiedSourceEvidenceService(DumpReadLimits.Default);
        var selection = await new ContextEvidenceBuilder().BuildAsync(report, [change.Id],
            (item, side, token) => service.ResolveFragmentAsync(new(identity, item, side, [dump], null),
                ContextPackWriter.MaximumFragmentBytes, token), CancellationToken.None);

        var bytes = await WriteAsync(report, selection);

        Assert.IsTrue(bytes.Length <= ContextPackWriter.MaximumSerializedBytes);
        var json = Encoding.UTF8.GetString(bytes);
        Assert.IsFalse(json.Contains(hostile, StringComparison.OrdinalIgnoreCase));
        using var document = JsonDocument.Parse(bytes);
        var old = document.RootElement.GetProperty("changes")[0].GetProperty("fragments").GetProperty("old");
        Assert.IsTrue(old.GetProperty("emittedBytes").GetInt32() <= ContextPackWriter.MaximumFragmentBytes);
        Assert.IsTrue(old.GetProperty("truncated").GetBoolean());
    }

    [TestMethod]
    public async Task ResolverFailureBecomesStructuredUnavailabilityInsteadOfFailingThePack()
    {
        using var fixture = new ReportFixture();
        var change = Change("change-failure");
        var identity = ReportTestData.Context().OldSource;
        var report = await ReportAsync(fixture, identity, change);

        var selection = await new ContextEvidenceBuilder().BuildAsync(report, [change.Id],
            (_, _, _) => throw new IOException(@"C:\private\locked.zip"), CancellationToken.None);
        var bytes = await WriteAsync(report, selection);

        var json = Encoding.UTF8.GetString(bytes);
        Assert.IsFalse(json.Contains(@"C:\private", StringComparison.OrdinalIgnoreCase));
        using var document = JsonDocument.Parse(bytes);
        var fragment = document.RootElement.GetProperty("changes")[0].GetProperty("fragments").GetProperty("old");
        Assert.IsFalse(fragment.GetProperty("available").GetBoolean());
        StringAssert.Contains(fragment.GetProperty("reason").GetString()!, "SourceUnavailable");
    }

    private static ClassifiedChange Change(string id) => new(id, "class:Vehicle/property:speed",
        RttiEntityKind.Property, ChangeKind.Modified, ChangeSeverity.ReviewRequired, ChangeConfidence.High,
        "RULE", "Rationale", [new("type", "Int32", "Float")], []);

    private static string ClassJson(string type, string group = "") =>
        $"{{\"name\":\"Vehicle\",\"flags\":0,\"props\":[{{\"type\":\"{type}\",\"name\":\"speed\",\"group\":{JsonSerializer.Serialize(group)},\"flags\":0}}],\"funcs\":[]}}";

    private static string CreateDump(string root, string name, string json)
    {
        var path = Path.Combine(root, name, "json", "classes", "Vehicle.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json, new UTF8Encoding(false));
        return Path.Combine(root, name);
    }

    private static async Task<InputIdentity> IdentityAsync(string path)
    {
        var source = await DumpSourceFactory.OpenAsync(path, DumpReadLimits.Default, CancellationToken.None);
        return new(source.DisplayName, null, false, source.SourceKind, source.Fingerprint.ContainerHash,
            source.Fingerprint.ContentHash, "1");
    }

    private static async Task<CanonicalReport> ReportAsync(ReportFixture fixture, InputIdentity identity,
        ClassifiedChange change)
    {
        var context = ReportTestData.Context() with
        {
            OldSource = identity,
            NewSource = identity,
            Changes = [change],
            Summary = DiffSummary.Create([change]),
        };
        var directory = await fixture.CreateAsync(Guid.NewGuid().ToString("N"), context);
        return await new CanonicalReportReader().ReadAsync(directory, CancellationToken.None);
    }

    private static async Task<byte[]> WriteAsync(CanonicalReport report, ContextSelection selection)
    {
        await using var output = new MemoryStream();
        await new ContextPackWriter().WriteAsync(report, selection, output, CancellationToken.None);
        return output.ToArray();
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-context-evidence-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }
        public void Dispose() => Directory.Delete(Path, true);
    }
}
