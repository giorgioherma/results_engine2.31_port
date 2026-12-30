using System.Text.Json;
using System.IO.Compression;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Mcp;
using RttiDiffAnalyzer.Discovery;
using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Reports;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ExplorerMcpToolsTests
{
    [TestMethod]
    public async Task DiscoveryPopulatesConfiguredRootsWithoutManualRegistration()
    {
        using var fixture = new ToolFixture();
        await fixture.CreateValidDumpAsync("auto-dump");
        await fixture.CreateUnregisteredReportAsync("auto-report", [Change("one", "class:Vehicle")]);

        var discovered = await McpRegistryService.DiscoverAsync(fixture.Paths, GuiSettings.Default, CancellationToken.None);

        Assert.AreEqual(1, discovered.Dumps.Count);
        Assert.AreEqual("auto-dump", discovered.Dumps[0].DisplayName);
        Assert.AreEqual(1, discovered.Reports.Count);
        Assert.AreEqual("auto-report", discovered.Reports[0].DisplayName);
    }

    [TestMethod]
    public void StatusAndRegisteredListsAreCompactPagedAndPathFree()
    {
        using var fixture = new ToolFixture();
        var service = fixture.Registry;
        for (var index = 0; index < 120; index++)
        {
            var path = fixture.CreateDirectory(Path.Combine("Dumps", $"dump-{index:D3}"));
            service.RegisterDump(Dump(path, $"dump-{index:D3}"), $"fingerprint-{index:D3}");
        }
        var tools = new ExplorerMcpTools(service);

        var status = tools.GetServerStatus();
        var first = tools.ListDumps(1_000, null);
        var repeated = tools.ListDumps(1_000, null);

        Assert.AreEqual("1.1", status.SchemaVersion);
        Assert.AreEqual("1.1", status.Data!.ContractVersion);
        Assert.AreEqual(100, first.Data!.Items.Count);
        Assert.AreEqual(120, first.Data.TotalCount);
        Assert.IsTrue(first.Data.Truncated);
        Assert.AreEqual(first.Data.NextCursor, repeated.Data!.NextCursor);
        Assert.IsFalse(JsonSerializer.Serialize(first).Contains(fixture.Root, StringComparison.OrdinalIgnoreCase));
        var second = tools.ListDumps(100, first.Data.NextCursor);
        Assert.AreEqual(20, second.Data!.Items.Count);
        Assert.IsFalse(second.Data.Truncated);
    }

    [TestMethod]
    public async Task ValidateDumpReturnsSafeIdentityAndStableNotFoundError()
    {
        using var fixture = new ToolFixture();
        var (path, fingerprint) = await fixture.CreateValidDumpAsync("valid");
        var id = fixture.Registry.RegisterDump(Dump(path, "valid"), fingerprint);
        var tools = new ExplorerMcpTools(fixture.Registry);

        var valid = await tools.ValidateDumpAsync(id, CancellationToken.None);
        var missing = await tools.ValidateDumpAsync("dump_unknown", CancellationToken.None);

        Assert.IsNull(valid.Error);
        Assert.IsTrue(valid.Data!.Valid);
        Assert.AreEqual(fingerprint, valid.Data.Identity!.ContentHash, ignoreCase: true);
        Assert.AreEqual(1, valid.Data.Counts!.Classes);
        Assert.AreEqual(McpErrorCodes.ObjectNotFound, missing.Error!.Code);
        Assert.IsFalse(missing.Error.Message.Contains(fixture.Root, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task AllowedFoldersAreReadOnlyAndRevokedKnownIdsReturnActionableDenial()
    {
        using var fixture = new ToolFixture();
        var customRoot = fixture.CreateDirectory("Custom");
        var customDump = await fixture.CreateValidDumpAsync("Custom/custom-dump", underBuiltInRoot: false);
        var granted = GuiSettings.Default with { AdditionalAllowedRoots = [customRoot] };
        var registry = await McpRegistryService.DiscoverAsync(fixture.Paths, granted, CancellationToken.None);
        var tools = new ExplorerMcpTools(registry);
        var knownId = registry.Dumps.Single().Id;

        var folders = tools.ListAllowedFolders();
        await registry.ReloadAsync(fixture.Paths, GuiSettings.Default, CancellationToken.None);
        var revoked = await tools.ValidateDumpAsync(knownId, CancellationToken.None);
        var unknown = await tools.ValidateDumpAsync("dump_unknown", CancellationToken.None);

        Assert.IsNull(folders.Error);
        var allowedFolders = folders.Data!;
        CollectionAssert.AreEquivalent(new[] { "BuiltIn", "BuiltIn", "Allowed" },
            allowedFolders.Select(item => item.Kind).ToArray());
        Assert.IsTrue(allowedFolders.Any(item => item.Path == Path.GetFullPath(customRoot) && item.Kind == "Allowed"));
        Assert.AreEqual(McpErrorCodes.AccessDenied, revoked.Error!.Code);
        StringAssert.Contains(revoked.Error.Message, Path.GetFullPath(customDump.Path));
        StringAssert.Contains(revoked.Error.Message, "Settings > Add allowed folder");
        Assert.AreEqual(McpErrorCodes.ObjectNotFound, unknown.Error!.Code);
        Assert.IsFalse(unknown.Error.Message.Contains(fixture.Root, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task ReportsSummarySearchDetailsAndEntityContextUseStableBoundedResults()
    {
        using var fixture = new ToolFixture();
        var changes = Enumerable.Range(0, 30).Select(index => Change(
            $"change-{index:D2}", index < 20 ? $"class:Vehicle/property:speed{index:D2}" : $"class:Player/property:health{index:D2}",
            index % 2 == 0 ? ChangeSeverity.Breaking : ChangeSeverity.ReviewRequired)).ToArray();
        var (reportId, _) = await fixture.CreateReportAsync("comparison", changes);
        var tools = new ExplorerMcpTools(fixture.Registry);

        var listed = tools.ListReports(null, null);
        var summary = await tools.GetReportSummaryAsync(reportId, CancellationToken.None);
        var search = await tools.SearchChangesAsync(new(reportId)
        {
            Text = "Vehicle",
            Severities = ["Breaking"],
            Domains = ["Vehicles"],
            PageSize = 5,
        }, CancellationToken.None);
        var details = await tools.GetChangeDetailsAsync(reportId, "change-00", CancellationToken.None);
        var context = await tools.GetEntityContextAsync(new(reportId, "class:Vehicle/property:speed00") { PageSize = 25 }, CancellationToken.None);

        Assert.AreEqual(1, listed.Data!.TotalCount);
        Assert.AreEqual(30, summary.Data!.Total);
        Assert.IsTrue(summary.Data.AffectedDomains.Any(item => item.DomainId == "Vehicles"));
        Assert.AreEqual(5, search.Data!.Items.Count);
        Assert.AreEqual(10, search.Data.TotalCount);
        Assert.IsTrue(search.Data.Truncated);
        Assert.AreEqual("change-00", details.Data!.Id);
        Assert.AreEqual("Before", details.Data.Deltas.Single().Before);
        Assert.IsTrue(details.Data.Annotations.Any(item => item.DomainId == "Vehicles"));
        Assert.AreEqual(1, context.Data!.Items.Count);
        Assert.AreEqual("change-00", context.Data.Items[0].Id);
    }

    [TestMethod]
    public async Task DomainFiltersAndAffectedOwnersAreValidatedBoundedAndDeterministic()
    {
        using var fixture = new ToolFixture();
        var changes = new[]
        {
            Change("vehicle-speed", "class:Vehicle/property:speed", ChangeSeverity.Breaking),
            Change("vehicle-weight", "class:Vehicle/property:weight", ChangeSeverity.ReviewRequired),
            Change("player-health", "class:Player/property:health", ChangeSeverity.Compatible),
            Change("unknown", "class:Mystery/property:value", ChangeSeverity.Informational),
        };
        var (reportId, _) = await fixture.CreateReportAsync("owners", changes);
        var tools = new ExplorerMcpTools(fixture.Registry);

        var vehicles = await tools.SearchChangesAsync(new(reportId) { Domains = ["Vehicles"] }, CancellationToken.None);
        var unknown = await tools.SearchChangesAsync(new(reportId) { Domains = ["Unknown"] }, CancellationToken.None);
        var unsupported = await tools.SearchChangesAsync(new(reportId) { Domains = ["FutureDomain"] }, CancellationToken.None);
        var first = await tools.ListAffectedOwnersAsync(new(reportId) { PageSize = 1 }, CancellationToken.None);
        var repeated = await tools.ListAffectedOwnersAsync(new(reportId) { PageSize = 1 }, CancellationToken.None);
        var second = await tools.ListAffectedOwnersAsync(new(reportId)
        {
            PageSize = 1,
            Cursor = first.Data!.NextCursor,
        }, CancellationToken.None);
        var vehicleOwners = await tools.ListAffectedOwnersAsync(new(reportId)
        {
            Domains = ["Vehicles"],
            Severities = ["Breaking", "ReviewRequired"],
        }, CancellationToken.None);

        Assert.AreEqual(2, vehicles.Data!.TotalCount);
        Assert.AreEqual("unknown", unknown.Data!.Items.Single().Id);
        Assert.AreEqual(McpErrorCodes.InvalidRequest, unsupported.Error!.Code);
        Assert.AreEqual(3, first.Data.TotalCount);
        Assert.AreEqual(first.Data.NextCursor, repeated.Data!.NextCursor);
        Assert.AreNotEqual(first.Data.Items.Single().OwnerPath, second.Data!.Items.Single().OwnerPath);
        var vehicle = vehicleOwners.Data!.Items.Single();
        Assert.AreEqual("class:Vehicle", vehicle.OwnerPath);
        Assert.AreEqual(2, vehicle.Total);
        Assert.AreEqual("Breaking", vehicle.HighestSeverity);
        Assert.AreEqual(2, vehicle.ByEntityKind.Single(item => item.Name == "Property").Count);
        Assert.IsTrue(vehicle.Domains.Any(item => item.DomainId == "Vehicles" && item.Count == 2));
        Assert.IsFalse(JsonSerializer.Serialize(vehicleOwners).Contains(fixture.Root, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task HostileQueriesRemainDataAndBadInputsReturnStableErrors()
    {
        using var fixture = new ToolFixture();
        var (reportId, _) = await fixture.CreateReportAsync("safe", [Change("one", "class:Player")]);
        var tools = new ExplorerMcpTools(fixture.Registry);

        var hostile = await tools.SearchChangesAsync(new(reportId) { Text = "'; Remove-Item C:\\\\*; --" }, CancellationToken.None);
        var cursor = await tools.SearchChangesAsync(new(reportId) { Cursor = "not-a-cursor" }, CancellationToken.None);
        var enums = await tools.SearchChangesAsync(new(reportId) { Severities = ["FutureSeverity"] }, CancellationToken.None);
        var absolute = await tools.GetReportSummaryAsync(fixture.Root, CancellationToken.None);

        Assert.AreEqual(0, hostile.Data!.Items.Count);
        Assert.AreEqual(McpErrorCodes.InvalidCursor, cursor.Error!.Code);
        Assert.AreEqual(McpErrorCodes.InvalidRequest, enums.Error!.Code);
        Assert.AreEqual(McpErrorCodes.ObjectNotFound, absolute.Error!.Code);
        var json = JsonSerializer.Serialize(new[] { cursor.Error, enums.Error, absolute.Error });
        Assert.IsFalse(json.Contains(fixture.Root, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task ContextExportIsExplicitBoundedAndConfinedToReports()
    {
        using var fixture = new ToolFixture();
        var (reportId, _) = await fixture.CreateReportAsync("context-source", [Change("one", "class:Vehicle")]);
        var tools = new ExplorerMcpTools(fixture.Registry, reportsRoot: fixture.Paths.Reports);

        var exported = await tools.ExportContextPackAsync(new(reportId, ["one"])
        {
            FileName = "vehicle-context.json",
        }, CancellationToken.None);
        var escaped = await tools.ExportContextPackAsync(new(reportId, ["one"])
        {
            FileName = "..\\outside.json",
        }, CancellationToken.None);

        Assert.IsNull(exported.Error);
        Assert.AreEqual("vehicle-context.json", exported.Data!.FileName);
        Assert.IsTrue(File.Exists(Path.Combine(fixture.Paths.Reports, "Context Packs", "vehicle-context.json")));
        Assert.AreEqual(McpErrorCodes.InvalidRequest, escaped.Error!.Code);
        Assert.IsFalse(File.Exists(Path.Combine(fixture.Root, "outside.json")));
        Assert.IsFalse(JsonSerializer.Serialize(exported).Contains(fixture.Root, StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task SourceFragmentsResolveRegisteredDirectoryAndZipWithoutPhysicalPaths()
    {
        using var fixture = new ToolFixture();
        var old = await fixture.CreateEvidenceDumpAsync("old-dir", "Float",
            new string('x', 40_000) + @"C:\private\secret.json", zip: false);
        var @new = await fixture.CreateEvidenceDumpAsync("new-zip", "Int32", string.Empty, zip: true);
        fixture.Registry.RegisterDump(Dump(old.Path, "old-dir"), old.Identity.ContentHash);
        fixture.Registry.RegisterDump(new(@new.Path, "new-zip", DumpSourceKind.Zip, 0, DumpCandidateState.Valid, null),
            @new.Identity.ContentHash);
        var change = Change("source-change", "class:Vehicle/property:speed");
        var (reportId, _) = await fixture.CreateReportAsync("source-report", [change], old.Identity, @new.Identity);
        var tools = new ExplorerMcpTools(fixture.Registry);

        var response = await tools.GetSourceFragmentsAsync(new(reportId, change.Id), CancellationToken.None);

        Assert.IsNull(response.Error);
        Assert.AreEqual("Exact", response.Data!.Old.State);
        Assert.AreEqual("Exact", response.Data.New.State);
        Assert.AreEqual("json/classes/Vehicle.json", response.Data.Old.LogicalPath);
        Assert.AreEqual("/props/0", response.Data.Old.Range!.JsonPointer);
        Assert.IsTrue(response.Data.Old.EmittedBytes <= 32 * 1024);
        Assert.IsTrue(response.Data.Old.Truncated);
        var json = JsonSerializer.Serialize(response);
        Assert.IsFalse(json.Contains(fixture.Root, StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(json.Contains(@"C:\private", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public async Task SourceFragmentsReturnStableErrorsAndStructuredUnavailableState()
    {
        using var fixture = new ToolFixture();
        var change = Change("source-change", "class:Vehicle/property:speed");
        var (reportId, _) = await fixture.CreateReportAsync("unavailable", [change]);
        var tools = new ExplorerMcpTools(fixture.Registry);

        var unavailable = await tools.GetSourceFragmentsAsync(new(reportId, change.Id), CancellationToken.None);
        var missingChange = await tools.GetSourceFragmentsAsync(new(reportId, "stale-change"), CancellationToken.None);
        var missingReport = await tools.GetSourceFragmentsAsync(new("report_stale", change.Id), CancellationToken.None);

        Assert.IsNull(unavailable.Error);
        Assert.AreEqual("SourceUnavailable", unavailable.Data!.Old.State);
        Assert.AreEqual(McpErrorCodes.ObjectNotFound, missingChange.Error!.Code);
        Assert.AreEqual(McpErrorCodes.ObjectNotFound, missingReport.Error!.Code);
    }

    [TestMethod]
    public async Task SourceFragmentsReportChangedAndAmbiguousSourcesWithoutGuessing()
    {
        using var fixture = new ToolFixture();
        var changed = await fixture.CreateEvidenceDumpAsync("changed", "Float", string.Empty, zip: false);
        fixture.Registry.RegisterDump(Dump(changed.Path, "changed"), changed.Identity.ContentHash);
        var change = Change("source-change", "class:Vehicle/property:speed");
        var (changedReportId, _) = await fixture.CreateReportAsync("changed-report", [change],
            changed.Identity, changed.Identity);
        await File.WriteAllTextAsync(Path.Combine(changed.Path, "json", "classes", "Vehicle.json"),
            "{\"name\":\"Vehicle\",\"flags\":0,\"props\":[],\"funcs\":[]}");
        var tools = new ExplorerMcpTools(fixture.Registry);

        var changedResponse = await tools.GetSourceFragmentsAsync(new(changedReportId, change.Id), CancellationToken.None);

        Assert.AreEqual("SourceChanged", changedResponse.Data!.Old.State);
        Assert.IsNull(changedResponse.Data.Old.Content);

        var ambiguous = await fixture.CreateAmbiguousDumpAsync("ambiguous");
        fixture.Registry.RegisterDump(Dump(ambiguous.Path, "ambiguous"), ambiguous.Identity.ContentHash);
        var (ambiguousReportId, _) = await fixture.CreateReportAsync("ambiguous-report", [change],
            ambiguous.Identity, ambiguous.Identity);
        var ambiguousResponse = await tools.GetSourceFragmentsAsync(new(ambiguousReportId, change.Id), CancellationToken.None);

        Assert.AreEqual("Ambiguous", ambiguousResponse.Data!.Old.State);
        Assert.IsNull(ambiguousResponse.Data.Old.Content);
    }

    [TestMethod]
    public void WriteProducingToolsHaveExplicitAnnotations()
    {
        var definitions = ExplorerMcpTools.Definitions.ToDictionary(item => item.Name, StringComparer.Ordinal);
        foreach (var name in new[] { "compare_dumps", "cancel_job", "export_context_pack" })
        {
            Assert.IsFalse(definitions[name].ReadOnly);
        }
        Assert.IsTrue(definitions["get_job_status"].ReadOnly);
        Assert.IsTrue(definitions["list_affected_owners"].ReadOnly);
        Assert.IsTrue(definitions["get_source_fragments"].ReadOnly);
        Assert.IsTrue(definitions["compare_dumps"].InputSchemaJson.Contains("oldDumpId", StringComparison.Ordinal));
        Assert.IsFalse(definitions.Values.Any(item => item.Name.Contains("delete", StringComparison.OrdinalIgnoreCase)));
    }

    private static DumpCandidate Dump(string path, string displayName) =>
        new(path, displayName, DumpSourceKind.Directory, 0, DumpCandidateState.Valid, null);

    private static ClassifiedChange Change(string id, string path, ChangeSeverity severity = ChangeSeverity.Breaking) =>
        new(id, path, RttiEntityKind.Property, ChangeKind.Modified, severity, ChangeConfidence.High,
            "PROPERTY_TYPE_CHANGED", "Synthetic property type changed.", [new("type", "Before", "After")], []);

    private sealed class ToolFixture : IDisposable
    {
        public ToolFixture()
        {
            Root = Path.Combine(Path.GetTempPath(), $"rtti-mcp-tools-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Root);
            var dumps = CreateDirectory("Dumps");
            var reports = CreateDirectory("Reports");
            Paths = new(Root, dumps, reports, Path.Combine(Root, "settings.json"), Path.Combine(Root, "Logs"));
            Registry = new(AllowedRootRegistry.Create(Paths, GuiSettings.Default));
        }

        public string Root { get; }
        public ApplicationPaths Paths { get; }
        public McpRegistryService Registry { get; }

        public string CreateDirectory(string relativePath)
        {
            var path = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(path);
            return path;
        }

        public async Task<(string Path, string Fingerprint)> CreateValidDumpAsync(string name,
            bool underBuiltInRoot = true)
        {
            var path = CreateDirectory(underBuiltInRoot ? Path.Combine("Dumps", name) : name);
            await WriteAsync(path, "json/classes/Player.json", "{\"name\":\"Player\",\"flags\":0,\"props\":[],\"funcs\":[]}");
            await WriteAsync(path, "json/enums/Mode.json", "{\"name\":\"Mode\",\"members\":[]}");
            await WriteAsync(path, "json/bitfields/Flags.json", "{\"name\":\"Flags\",\"members\":[]}");
            await WriteAsync(path, "json/globals.json", "{\"funcs\":[]}");
            var source = await DumpSourceFactory.OpenAsync(path, DumpReadLimits.Default, CancellationToken.None);
            return (path, source.Fingerprint.ContentHash);
        }

        public async Task<(string Id, string Path)> CreateReportAsync(string name, ClassifiedChange[] changes,
            InputIdentity? oldSource = null, InputIdentity? newSource = null)
        {
            var directory = await CreateUnregisteredReportAsync(name, changes, oldSource, newSource);
            var descriptor = (await ReportCatalog.ScanAsync(Paths.Reports, CancellationToken.None)).Single(item => item.DirectoryPath == directory);
            return (Registry.RegisterReport(descriptor, $"report-{name}"), directory);
        }

        public async Task<string> CreateUnregisteredReportAsync(string name, ClassifiedChange[] changes,
            InputIdentity? oldSource = null, InputIdentity? newSource = null)
        {
            var context = ReportTestData.Context() with
            {
                Changes = changes,
                Summary = DiffSummary.Create(changes),
                OldSource = oldSource ?? ReportTestData.Context().OldSource,
                NewSource = newSource ?? ReportTestData.Context().NewSource,
            };
            var directory = Path.Combine(Paths.Reports, name);
            await ReportSetPublisher.PublishAsync(directory, false, [new JsonReportWriter()], new ManifestWriter(), context, CancellationToken.None);
            return directory;
        }

        public async Task<(string Path, InputIdentity Identity)> CreateEvidenceDumpAsync(
            string name, string type, string group, bool zip)
        {
            var directory = CreateDirectory(Path.Combine("Dumps", name + "-source"));
            var json = JsonSerializer.Serialize(new
            {
                name = "Vehicle",
                flags = 0,
                props = new[] { new { type, name = "speed", group, flags = 0 } },
                funcs = Array.Empty<object>(),
            });
            await WriteAsync(directory, "json/classes/Vehicle.json", json);
            string path = directory;
            if (zip)
            {
                path = Path.Combine(Paths.Dumps, name + ".zip");
                ZipFile.CreateFromDirectory(directory, path, CompressionLevel.NoCompression, includeBaseDirectory: false);
            }
            var source = await DumpSourceFactory.OpenAsync(path, DumpReadLimits.Default, CancellationToken.None);
            return (path, new(source.DisplayName, null, false, source.SourceKind, source.Fingerprint.ContainerHash,
                source.Fingerprint.ContentHash, "1"));
        }

        public async Task<(string Path, InputIdentity Identity)> CreateAmbiguousDumpAsync(string name)
        {
            var directory = CreateDirectory(Path.Combine("Dumps", name));
            var member = new { type = "Float", name = "speed", flags = 0 };
            var json = JsonSerializer.Serialize(new
            {
                name = "Vehicle",
                flags = 0,
                props = new[] { member, member },
                funcs = Array.Empty<object>(),
            });
            await WriteAsync(directory, "json/classes/Vehicle.json", json);
            var source = await DumpSourceFactory.OpenAsync(directory, DumpReadLimits.Default, CancellationToken.None);
            return (directory, new(source.DisplayName, null, false, source.SourceKind, source.Fingerprint.ContainerHash,
                source.Fingerprint.ContentHash, "1"));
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
