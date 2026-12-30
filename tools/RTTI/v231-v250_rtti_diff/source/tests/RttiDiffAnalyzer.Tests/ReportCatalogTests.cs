using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Reports;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ReportCatalogTests
{
    [TestMethod]
    public async Task DiscoversManifestSetsAndVerifiesAllListedArtifacts()
    {
        using var fixture = new ReportFixture();
        var directory = await fixture.CreateAsync("valid");
        await File.WriteAllTextAsync(Path.Combine(directory, "unlisted.json"), "not a report");
        var reports = await ReportCatalog.ScanAsync(fixture.Root, CancellationToken.None);
        Assert.AreEqual(1, reports.Count);
        Assert.AreEqual(directory, reports[0].DirectoryPath);
        Assert.AreEqual(ReportIntegrityState.Valid, reports[0].State);
        Assert.AreEqual(1, reports[0].Artifacts.Count);
        Assert.AreEqual(0, reports[0].Diagnostics.Count);
        Assert.AreEqual("old.zip", reports[0].OldSource!.DisplayName);
    }

    [TestMethod]
    public async Task MissingAndCorruptEntriesDoNotAbortOtherEntries()
    {
        using var fixture = new ReportFixture();
        await fixture.CreateAsync("valid");
        var missing = await fixture.CreateAsync("missing");
        File.Delete(Path.Combine(missing, "rtti-diff-report.json"));
        var corrupt = await fixture.CreateAsync("corrupt");
        await File.WriteAllTextAsync(Path.Combine(corrupt, "rtti-diff-manifest.json"), "{");
        Directory.CreateDirectory(Path.Combine(fixture.Root, "no-manifest"));
        var reports = await ReportCatalog.ScanAsync(fixture.Root, CancellationToken.None);
        CollectionAssert.AreEqual(new[] { "corrupt", "missing", "no-manifest", "valid" }, reports.Select(item => item.DisplayName).ToArray());
        CollectionAssert.AreEqual(new[] { ReportIntegrityState.Corrupt, ReportIntegrityState.Missing, ReportIntegrityState.Missing, ReportIntegrityState.Valid }, reports.Select(item => item.State).ToArray());
        Assert.IsTrue(reports.Take(3).All(item => item.Diagnostics.Count > 0));
        StringAssert.Contains(string.Join(" ", reports.Single(item => item.DisplayName == "missing").Diagnostics),
            "rtti-diff-report.json");
    }

    [TestMethod]
    public async Task SameLengthTamperingFailsSha256Verification()
    {
        using var fixture = new ReportFixture();
        var directory = await fixture.CreateAsync("tampered");
        var file = Path.Combine(directory, "rtti-diff-report.json");
        var bytes = await File.ReadAllBytesAsync(file);
        bytes[^1] ^= 1;
        await File.WriteAllBytesAsync(file, bytes);
        var report = (await ReportCatalog.ScanAsync(fixture.Root, CancellationToken.None)).Single();
        Assert.AreEqual(ReportIntegrityState.Corrupt, report.State);
        StringAssert.Contains(string.Join(" ", report.Diagnostics), "SHA-256");
        StringAssert.Contains(string.Join(" ", report.Diagnostics), "rtti-diff-report.json");
    }

    [TestMethod]
    public async Task RecordedByteLengthIsVerifiedIndependentlyOfHash()
    {
        using var fixture = new ReportFixture();
        var directory = await fixture.CreateAsync("length");
        await fixture.EditManifestAsync(directory, node => node["artifacts"]![0]!["byteLength"] = 1);
        var report = (await ReportCatalog.ScanAsync(fixture.Root, CancellationToken.None)).Single();
        Assert.AreEqual(ReportIntegrityState.Corrupt, report.State);
        StringAssert.Contains(string.Join(" ", report.Diagnostics), "length");
        StringAssert.Contains(string.Join(" ", report.Diagnostics), "rtti-diff-report.json");
    }

    [TestMethod]
    public async Task InvalidCanonicalSchemaIsCataloguedAsCorruptAndCannotBeRead()
    {
        using var fixture = new ReportFixture();
        var directory = await fixture.CreateAsync("invalid-schema", edit: node => node["schemaVersion"] = "2.0");

        var report = (await ReportCatalog.ScanAsync(fixture.Root, CancellationToken.None)).Single();

        Assert.AreEqual(ReportIntegrityState.Corrupt, report.State);
        StringAssert.Contains(string.Join(" ", report.Diagnostics), "rtti-diff-report.json");
        StringAssert.Contains(string.Join(" ", report.Diagnostics), "schema");
        await Assert.ThrowsExceptionAsync<InvalidDataException>(() =>
            new CanonicalReportReader().ReadAsync(directory, CancellationToken.None));
    }

    [TestMethod]
    public async Task InaccessibleArtifactHasDistinctSafeDiagnostic()
    {
        using var fixture = new ReportFixture();
        var directory = await fixture.CreateAsync("inaccessible");
        var artifact = Path.Combine(directory, "rtti-diff-report.json");
        File.Delete(artifact);
        Directory.CreateDirectory(artifact);

        var report = (await ReportCatalog.ScanAsync(fixture.Root, CancellationToken.None)).Single();

        Assert.AreEqual(ReportIntegrityState.Corrupt, report.State);
        StringAssert.Contains(string.Join(" ", report.Diagnostics), "rtti-diff-report.json");
        StringAssert.Contains(string.Join(" ", report.Diagnostics), "inaccessible");
        Assert.IsFalse(string.Join(" ", report.Diagnostics).Contains(fixture.Root, StringComparison.OrdinalIgnoreCase));
    }

    [DataTestMethod]
    [DataRow("../outside.json")]
    [DataRow("nested/../../outside.json")]
    [DataRow("nested/../rtti-diff-report.json")]
    [DataRow("..\\outside.json")]
    [DataRow("C:\\outside.json")]
    [DataRow("C:outside.json")]
    [DataRow("/outside.json")]
    [DataRow("\\\\server\\share\\report.json")]
    [DataRow("rtti-diff-report.json:stream")]
    public async Task RejectsUnsafeManifestPathsBeforeOpeningArtifacts(string path)
    {
        using var fixture = new ReportFixture();
        var directory = await fixture.CreateAsync("unsafe");
        await fixture.EditManifestAsync(directory, node => node["artifacts"]![0]!["fileName"] = path);
        var report = (await ReportCatalog.ScanAsync(fixture.Root, CancellationToken.None)).Single();
        Assert.AreEqual(ReportIntegrityState.Corrupt, report.State);
        StringAssert.Contains(string.Join(" ", report.Diagnostics), "path");
    }

    [TestMethod]
    public async Task SupportsNestedArtifactsAndIgnoresUnknownManifestFields()
    {
        using var fixture = new ReportFixture();
        var directory = await fixture.CreateAsync("nested");
        Directory.CreateDirectory(Path.Combine(directory, "nested"));
        File.Move(Path.Combine(directory, "rtti-diff-report.json"), Path.Combine(directory, "nested", "report.json"));
        await fixture.EditManifestAsync(directory, node =>
        {
            node["future"] = true;
            node["artifacts"]![0]!["fileName"] = "nested/report.json";
        });
        Assert.AreEqual(ReportIntegrityState.Valid, (await ReportCatalog.ScanAsync(fixture.Root, CancellationToken.None)).Single().State);
    }

    [TestMethod]
    public async Task RejectsDuplicateArtifactPathsAndUnsupportedManifestSchema()
    {
        using var fixture = new ReportFixture();
        var duplicate = await fixture.CreateAsync("duplicate");
        await fixture.EditManifestAsync(duplicate, node => ((JsonArray)node["artifacts"]!).Add(node["artifacts"]![0]!.DeepClone()));
        var schema = await fixture.CreateAsync("schema");
        await fixture.EditManifestAsync(schema, node => node["schemaVersion"] = "1.1");
        Assert.IsTrue((await ReportCatalog.ScanAsync(fixture.Root, CancellationToken.None)).All(item => item.State == ReportIntegrityState.Corrupt));
    }

    [TestMethod]
    public async Task DoesNotFollowReportDirectoryJunctions()
    {
        using var fixture = new ReportFixture();
        var outside = Path.Combine(fixture.Root, "..", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(outside);
        var link = Path.Combine(fixture.Root, "linked");
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{link}\" \"{outside}\"") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true });
                process!.WaitForExit();
                Assert.AreEqual(0, process.ExitCode);
            }
            else Directory.CreateSymbolicLink(link, outside);
            var report = (await ReportCatalog.ScanAsync(fixture.Root, CancellationToken.None)).Single();
            Assert.AreEqual(ReportIntegrityState.Corrupt, report.State);
            StringAssert.Contains(string.Join(" ", report.Diagnostics), "Reparse");
        }
        finally
        {
            if (Directory.Exists(link)) Directory.Delete(link);
            Directory.Delete(outside);
        }
    }

    [TestMethod]
    public async Task CancellationIsPropagated()
    {
        using var fixture = new ReportFixture();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => ReportCatalog.ScanAsync(fixture.Root, cancellation.Token));
    }
}

internal sealed class ReportFixture : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "rtti-reports-" + Guid.NewGuid().ToString("N"));

    public ReportFixture() => Directory.CreateDirectory(Root);

    public async Task<string> CreateAsync(string name, ReportContext? context = null, Action<JsonObject>? edit = null)
    {
        context ??= ReportTestData.Context();
        var directory = Path.Combine(Root, name);
        Directory.CreateDirectory(directory);
        await using var output = new MemoryStream();
        await new JsonReportWriter().WriteAsync(output, context, CancellationToken.None);
        var node = JsonNode.Parse(output.ToArray())!.AsObject();
        edit?.Invoke(node);
        var bytes = JsonSerializer.SerializeToUtf8Bytes(node);
        await File.WriteAllBytesAsync(Path.Combine(directory, "rtti-diff-report.json"), bytes);
        await WriteManifestAsync(directory, context, bytes);
        return directory;
    }

    public async Task WriteManifestAsync(string directory, ReportContext context, byte[] bytes)
    {
        var artifacts = new[] { new OutputArtifact("rtti-diff-report.json", bytes.LongLength, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()) };
        await using var manifest = File.Create(Path.Combine(directory, "rtti-diff-manifest.json"));
        await new ManifestWriter().WriteAsync(manifest, context, artifacts, CancellationToken.None);
    }

    public async Task EditManifestAsync(string directory, Action<JsonObject> edit)
    {
        var path = Path.Combine(directory, "rtti-diff-manifest.json");
        var node = JsonNode.Parse(await File.ReadAllTextAsync(path))!.AsObject();
        edit(node);
        await File.WriteAllTextAsync(path, node.ToJsonString());
    }

    public void Dispose()
    {
        var resolved = Path.GetFullPath(Root);
        var temporary = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())) + Path.DirectorySeparatorChar;
        if (!resolved.StartsWith(temporary, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Fixture escaped temporary root.");
        Directory.Delete(resolved, true);
    }
}
