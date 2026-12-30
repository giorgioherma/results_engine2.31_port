using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Mcp;
using RttiDiffAnalyzer.Discovery;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reports;
using RttiDiffAnalyzer.Reporting;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class McpRegistryServiceTests
{
    [TestMethod]
    public void RegistersValidatedDirectoryZipAndCatalogedReportWithOpaqueDeterministicIds()
    {
        using var temp = new RegistryFixture();
        var directory = temp.CreateDirectory(Path.Combine("Dumps", "directory-dump"));
        var zip = temp.CreateFile(Path.Combine("Dumps", "archive.zip"));
        var reportPath = temp.CreateDirectory(Path.Combine("Reports", "comparison-report"));
        var service = temp.CreateService();

        var directoryId = service.RegisterDump(ValidDump(directory, DumpSourceKind.Directory), "AA11");
        var repeatedId = service.RegisterDump(ValidDump(directory, DumpSourceKind.Directory), "aa11");
        var zipId = service.RegisterDump(ValidDump(zip, DumpSourceKind.Zip), "BB22");
        var reportId = service.RegisterReport(ValidReport(reportPath), "CC33");

        Assert.AreEqual(directoryId, repeatedId);
        StringAssert.StartsWith(directoryId, "dump_");
        StringAssert.StartsWith(reportId, "report_");
        Assert.IsFalse(directoryId.Contains("directory-dump", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(reportId.Contains("comparison-report", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(service.TryResolveDump(directoryId, out var resolvedDirectory));
        Assert.AreEqual(Path.GetFullPath(directory), resolvedDirectory);
        Assert.IsTrue(service.TryResolveDump(zipId, out var resolvedZip));
        Assert.AreEqual(Path.GetFullPath(zip), resolvedZip);
        Assert.IsTrue(service.TryResolveReport(reportId, out var resolvedReport));
        Assert.AreEqual(Path.GetFullPath(reportPath), resolvedReport);
    }

    [TestMethod]
    public void RejectsInvalidMissingOutsideAndAbsoluteIdInputs()
    {
        using var temp = new RegistryFixture();
        var outside = temp.CreateDirectory(Path.Combine("Outside", "dump"));
        var missing = Path.Combine(temp.Paths.Dumps, "missing.zip");
        var service = temp.CreateService();

        Assert.ThrowsException<InvalidOperationException>(() =>
            service.RegisterDump(ValidDump(outside, DumpSourceKind.Directory), "outside"));
        Assert.ThrowsException<InvalidOperationException>(() =>
            service.RegisterDump(ValidDump(missing, DumpSourceKind.Zip), "missing"));
        Assert.ThrowsException<InvalidOperationException>(() =>
            service.RegisterDump(ValidDump(temp.Paths.Dumps, DumpSourceKind.Directory) with { State = DumpCandidateState.Invalid }, "invalid"));
        Assert.IsFalse(service.TryResolveDump(temp.Paths.Dumps, out _));
        Assert.IsFalse(service.TryResolveReport(Path.Combine(temp.Paths.Reports, "report"), out _));
        Assert.IsFalse(service.TryResolveDump("dump_not-registered", out _));
    }

    [TestMethod]
    public void DuplicateFingerprintsDeduplicateAndResolveDeterministically()
    {
        using var temp = new RegistryFixture();
        var later = temp.CreateDirectory(Path.Combine("Dumps", "z-copy"));
        var earlier = temp.CreateDirectory(Path.Combine("Dumps", "a-copy"));
        var service = temp.CreateService();

        var firstId = service.RegisterDump(ValidDump(later, DumpSourceKind.Directory), "same-content");
        var secondId = service.RegisterDump(ValidDump(earlier, DumpSourceKind.Directory), "same-content");

        Assert.AreEqual(firstId, secondId);
        Assert.IsTrue(service.TryResolveDump(firstId, out var resolved));
        Assert.AreEqual(Path.GetFullPath(earlier), resolved);
        Assert.AreEqual(1, service.Dumps.Count);
    }

    [TestMethod]
    public async Task RefreshGateGrantsAndRevokesCustomDumpAndReportOnTheSameRegistry()
    {
        using var temp = new RegistryFixture();
        var customRoot = temp.CreateDirectory("Custom");
        var dumpPath = await temp.CreateValidDumpAsync(Path.Combine("Custom", "custom-dump"));
        var reportPath = await temp.CreateValidReportAsync(Path.Combine("Custom", "custom-report"));
        await temp.SaveSettingsAsync(GuiSettings.Default);
        var service = await McpRegistryService.DiscoverAsync(temp.Paths, GuiSettings.Default, CancellationToken.None);
        var gate = new McpRegistryRefreshGate(temp.Paths, GuiSettings.Default, service);

        await temp.SaveSettingsAsync(GuiSettings.Default with { AdditionalAllowedRoots = [customRoot] });
        await gate.EnsureCurrentAsync(CancellationToken.None);

        Assert.IsTrue(service.Dumps.Any(item => item.DisplayName == "custom-dump"));
        Assert.IsTrue(service.Reports.Any(item => item.DisplayName == "custom-report"));
        var dumpId = service.Dumps.Single(item => item.DisplayName == "custom-dump").Id;
        var reportId = service.Reports.Single(item => item.DisplayName == "custom-report").Id;
        Assert.IsTrue(service.TryResolveDump(dumpId, out var resolvedDump));
        Assert.AreEqual(Path.GetFullPath(dumpPath), resolvedDump);
        Assert.IsTrue(service.TryResolveReport(reportId, out var resolvedReport));
        Assert.AreEqual(Path.GetFullPath(reportPath), resolvedReport);

        await temp.SaveSettingsAsync(GuiSettings.Default);
        await gate.EnsureCurrentAsync(CancellationToken.None);

        Assert.AreEqual(0, service.Dumps.Count);
        Assert.AreEqual(0, service.Reports.Count);
        var dumpResolution = service.ResolveDump(dumpId);
        var reportResolution = service.ResolveReport(reportId);
        Assert.AreEqual(McpPathResolutionKind.AccessDenied, dumpResolution.Kind);
        Assert.AreEqual(Path.GetFullPath(dumpPath), dumpResolution.RequiredDirectory);
        Assert.AreEqual(McpPathResolutionKind.AccessDenied, reportResolution.Kind);
        Assert.AreEqual(Path.GetFullPath(reportPath), reportResolution.RequiredDirectory);
    }

    [TestMethod]
    public async Task RegrantingExactRequiredDirectoriesRestoresKnownDumpAndReportIds()
    {
        using var temp = new RegistryFixture();
        var customRoot = temp.CreateDirectory("Custom");
        var dumpPath = await temp.CreateValidDumpAsync(Path.Combine("Custom", "custom-dump"));
        var reportPath = await temp.CreateValidReportAsync(Path.Combine("Custom", "custom-report"));
        var granted = GuiSettings.Default with { AdditionalAllowedRoots = [customRoot] };
        var service = await McpRegistryService.DiscoverAsync(temp.Paths, granted, CancellationToken.None);
        var dumpId = service.Dumps.Single(item => item.DisplayName == "custom-dump").Id;
        var reportId = service.Reports.Single(item => item.DisplayName == "custom-report").Id;

        await service.ReloadAsync(temp.Paths, GuiSettings.Default, CancellationToken.None);
        Assert.AreEqual(McpPathResolutionKind.AccessDenied, service.ResolveDump(dumpId).Kind);
        Assert.AreEqual(McpPathResolutionKind.AccessDenied, service.ResolveReport(reportId).Kind);

        var exactGrants = GuiSettings.Default with { AdditionalAllowedRoots = [dumpPath, reportPath] };
        await service.ReloadAsync(temp.Paths, exactGrants, CancellationToken.None);

        Assert.AreEqual(McpPathResolutionKind.Found, service.ResolveDump(dumpId).Kind);
        Assert.AreEqual(McpPathResolutionKind.Found, service.ResolveReport(reportId).Kind);
    }

    [TestMethod]
    public async Task ReloadSkipsUnsafeReportCandidateAndKeepsSafeObjectsWhenLinksAreAvailable()
    {
        using var temp = new RegistryFixture();
        var customRoot = temp.CreateDirectory("Custom");
        await temp.CreateValidReportAsync(Path.Combine("Custom", "safe-report"));
        var outsideReport = await temp.CreateValidReportAsync(Path.Combine("Outside", "linked-report"));
        var link = Path.Combine(customRoot, "unsafe-link");
        if (!TestDirectoryLink.TryCreate(link, outsideReport, out var diagnostic))
        {
            Assert.Inconclusive($"Directory links are unavailable on this runner: {diagnostic}");
            return;
        }

        try
        {
            var settings = GuiSettings.Default with { AdditionalAllowedRoots = [customRoot] };
            var service = await McpRegistryService.DiscoverAsync(temp.Paths, settings, CancellationToken.None);

            CollectionAssert.AreEqual(new[] { "safe-report" }, service.Reports.Select(item => item.DisplayName).ToArray());
            Assert.AreEqual(0, service.Dumps.Count);
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    private static DumpCandidate ValidDump(string path, DumpSourceKind kind) =>
        new(path, Path.GetFileName(Path.TrimEndingDirectorySeparator(path)), kind, 0, DumpCandidateState.Valid, null);

    private static ReportDescriptor ValidReport(string path) =>
        new(path, Path.GetFileName(path), ReportIntegrityState.Valid, Array.Empty<string>(), Array.Empty<RttiDiffAnalyzer.Reporting.OutputArtifact>());

    private sealed class RegistryFixture : IDisposable
    {
        public RegistryFixture()
        {
            Root = Path.Combine(Path.GetTempPath(), $"rtti-mcp-registry-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Root);
            var dumps = CreateDirectory("Dumps");
            var reports = CreateDirectory("Reports");
            Paths = new(Root, dumps, reports, Path.Combine(Root, "settings.json"), Path.Combine(Root, "Logs"));
        }

        public string Root { get; }
        public ApplicationPaths Paths { get; }
        public McpRegistryService CreateService() => new(AllowedRootRegistry.Create(Paths, GuiSettings.Default));

        public Task SaveSettingsAsync(GuiSettings settings) =>
            new GuiSettingsStore().SaveAsync(Paths.Settings, settings, CancellationToken.None);

        public async Task<string> CreateValidDumpAsync(string relativePath)
        {
            var path = CreateDirectory(relativePath);
            await WriteAsync(path, "json/classes/Player.json", "{\"name\":\"Player\",\"flags\":0,\"props\":[],\"funcs\":[]}");
            await WriteAsync(path, "json/enums/Mode.json", "{\"name\":\"Mode\",\"members\":[]}");
            await WriteAsync(path, "json/bitfields/Flags.json", "{\"name\":\"Flags\",\"members\":[]}");
            await WriteAsync(path, "json/globals.json", "{\"funcs\":[]}");
            return path;
        }

        public async Task<string> CreateValidReportAsync(string relativePath)
        {
            var directory = Path.Combine(Root, relativePath);
            await ReportSetPublisher.PublishAsync(directory, false, [new JsonReportWriter()], new ManifestWriter(),
                ReportTestData.Context(), CancellationToken.None);
            return directory;
        }

        public string CreateDirectory(string relativePath)
        {
            var path = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(path);
            return path;
        }

        public string CreateFile(string relativePath)
        {
            var path = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "fixture");
            return path;
        }

        private static async Task WriteAsync(string root, string relativePath, string contents)
        {
            var path = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, contents);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
        }
    }
}
