using System.Text.Json;
using RttiDiffAnalyzer.Cli;
using RttiDiffAnalyzer.Cli.Gui;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ApplicationDataMigrationTests
{
    [TestMethod]
    public async Task FreshInstallUsesNewPathsWithoutCreatingLegacyTrees()
    {
        using var fixture = new MigrationFixture();
        var result = await new ApplicationDataMigration().MigrateAsync(fixture.Paths, CancellationToken.None);
        result.Paths.EnsureManagedFolders();

        Assert.AreEqual(fixture.Paths, result.Paths);
        Assert.IsNull(result.Warning);
        Assert.IsTrue(Directory.Exists(result.Paths.Dumps));
        Assert.IsFalse(Directory.Exists(fixture.Paths.LegacyDataRoot));
        Assert.IsFalse(File.Exists(fixture.Paths.Settings));
    }

    [TestMethod]
    public async Task EmptyLegacyTreeDoesNotTriggerFallbackOrWarning()
    {
        using var fixture = new MigrationFixture();
        Directory.CreateDirectory(fixture.Paths.LegacyDumps!);
        Directory.CreateDirectory(fixture.Paths.LegacyReports!);

        var result = await new ApplicationDataMigration().MigrateAsync(fixture.Paths, CancellationToken.None);

        Assert.AreEqual(fixture.Paths, result.Paths);
        Assert.IsNull(result.Warning);
    }

    [TestMethod]
    public async Task InaccessibleLegacyTreeFallsBackToCurrentPathsWithWarning()
    {
        using var fixture = new MigrationFixture();
        var fileSystem = new InaccessibleLegacyFileSystem(fixture.Paths.LegacyDumps!);

        var result = await new ApplicationDataMigration(fileSystem)
            .MigrateAsync(fixture.Paths, CancellationToken.None);

        Assert.AreEqual(fixture.Paths, result.Paths);
        StringAssert.Contains(result.Warning!, "Unable to inspect legacy data");
        StringAssert.Contains(result.Warning!, fixture.Paths.LegacyDumps!);
    }

    [TestMethod]
    public async Task PartiallyInaccessibleLegacyTreeNeverSelectsLegacyPaths()
    {
        using var fixture = new MigrationFixture();
        var fileSystem = new PartiallyInaccessibleLegacyFileSystem(
            fixture.Paths.LegacyDumps!, fixture.Paths.LegacyReports!);

        var result = await new ApplicationDataMigration(fileSystem)
            .MigrateAsync(fixture.Paths, CancellationToken.None);

        Assert.AreEqual(fixture.Paths, result.Paths);
        StringAssert.Contains(result.Warning!, "Unable to inspect legacy data");
        Assert.AreEqual(2, fileSystem.Probed.Count);
        CollectionAssert.Contains(fileSystem.Probed, fixture.Paths.LegacyDumps!);
        CollectionAssert.Contains(fileSystem.Probed, fixture.Paths.LegacyReports!);
    }

    [TestMethod]
    public async Task LegacyOnlyDataIsUsedInPlaceWithVisibleWarningAndNoCopies()
    {
        using var fixture = new MigrationFixture();
        var dump = fixture.Write(fixture.Paths.LegacyDumps!, "dump.bin", "dump-content");
        var report = fixture.Write(fixture.Paths.LegacyReports!, "report.html", "report-content");

        var result = await new ApplicationDataMigration().MigrateAsync(fixture.Paths, CancellationToken.None);
        result.Paths.EnsureManagedFolders();

        Assert.AreEqual(fixture.Paths.LegacyDataRoot, result.Paths.DataRoot);
        Assert.AreEqual(fixture.Paths.LegacyDumps, result.Paths.Dumps);
        Assert.AreEqual(fixture.Paths.LegacyReports, result.Paths.Reports);
        Assert.AreEqual(fixture.Paths.Settings, result.Paths.Settings);
        StringAssert.Contains(result.Warning!, fixture.Paths.LegacyDataRoot!);
        Assert.AreEqual("dump-content", File.ReadAllText(dump));
        Assert.AreEqual("report-content", File.ReadAllText(report));
        Assert.IsFalse(Directory.Exists(fixture.Paths.DataRoot));
    }

    [TestMethod]
    public async Task BothRootsPreferNewDataWithoutOverwritingOrMergingTrees()
    {
        using var fixture = new MigrationFixture();
        var current = fixture.Write(fixture.Paths.Dumps, "same.bin", "current");
        var legacy = fixture.Write(fixture.Paths.LegacyDumps!, "same.bin", "legacy");
        fixture.Write(fixture.Paths.LegacyReports!, "old.html", "legacy-report");

        var result = await new ApplicationDataMigration().MigrateAsync(fixture.Paths, CancellationToken.None);

        Assert.AreEqual(fixture.Paths, result.Paths);
        StringAssert.Contains(result.Warning!, fixture.Paths.LegacyDataRoot!);
        Assert.AreEqual("current", File.ReadAllText(current));
        Assert.AreEqual("legacy", File.ReadAllText(legacy));
        Assert.IsFalse(Directory.Exists(fixture.Paths.Reports));
    }

    [TestMethod]
    public async Task LegacySchemaOneSettingsAreCopiedAsCurrentSchemaWithoutChangingLegacyFile()
    {
        using var fixture = new MigrationFixture();
        const string json = """{"schemaVersion":1,"format":"Html","recentSources":[],"openAfterRun":true}""";
        fixture.Write(Path.GetDirectoryName(fixture.Paths.LegacySettings!)!, "settings.json", json);

        var result = await new ApplicationDataMigration().MigrateAsync(fixture.Paths, CancellationToken.None);
        var loaded = await new GuiSettingsStore().LoadAsync(result.Paths.Settings, CancellationToken.None);

        Assert.AreEqual(json, File.ReadAllText(fixture.Paths.LegacySettings!));
        Assert.AreEqual(3, loaded.Settings.SchemaVersion);
        Assert.AreEqual(CliReportFormat.Html, loaded.Settings.Format);
        Assert.IsTrue(loaded.Settings.OpenAfterRun);
        Assert.AreEqual(0, loaded.Settings.AdditionalAllowedRoots.Count);
        using var document = JsonDocument.Parse(File.ReadAllText(fixture.Paths.Settings));
        Assert.AreEqual(3, document.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.AreEqual(0, Directory.GetFiles(Path.GetDirectoryName(fixture.Paths.Settings)!, "*.tmp").Length);
    }

    [TestMethod]
    public async Task ExistingNewSettingsAreNeverOverwrittenAndLegacyLocationIsVisible()
    {
        using var fixture = new MigrationFixture();
        const string current = """{"schemaVersion":2,"format":"Json"}""";
        const string legacy = """{"schemaVersion":1,"format":"Html"}""";
        fixture.Write(Path.GetDirectoryName(fixture.Paths.Settings)!, "settings.json", current);
        fixture.Write(Path.GetDirectoryName(fixture.Paths.LegacySettings!)!, "settings.json", legacy);

        var result = await new ApplicationDataMigration().MigrateAsync(fixture.Paths, CancellationToken.None);

        Assert.AreEqual(current, File.ReadAllText(fixture.Paths.Settings));
        Assert.AreEqual(legacy, File.ReadAllText(fixture.Paths.LegacySettings!));
        StringAssert.Contains(result.Warning!, fixture.Paths.LegacySettings!);
    }

    [TestMethod]
    public async Task DestinationCreatedDuringSettingsMigrationIsNotOverwritten()
    {
        using var fixture = new MigrationFixture();
        var fileSystem = new RecordingApplicationFileSystem();
        const string original = """{"schemaVersion":1,"format":"Html"}""";
        const string concurrent = """{"schemaVersion":2,"format":"Json"}""";
        fileSystem = new RecordingApplicationFileSystem
        {
            BeforeMove = (_, destination) => fileSystem.Files[destination] = concurrent,
        };
        fileSystem.Files[fixture.Paths.LegacySettings!] = original;

        var result = await new ApplicationDataMigration(fileSystem).MigrateAsync(fixture.Paths, CancellationToken.None);

        Assert.AreEqual(concurrent, fileSystem.Files[fixture.Paths.Settings]);
        Assert.AreEqual(original, fileSystem.Files[fixture.Paths.LegacySettings!]);
        Assert.IsFalse(fileSystem.LastMoveOverwrite);
        Assert.AreEqual(2, fileSystem.Files.Count);
        StringAssert.Contains(result.Warning!, fixture.Paths.LegacySettings!);
    }

    [TestMethod]
    public async Task InvalidLegacySettingsReturnWarningAndDoNotCreateDestination()
    {
        using var fixture = new MigrationFixture();
        fixture.Write(Path.GetDirectoryName(fixture.Paths.LegacySettings!)!, "settings.json", "{bad-json");

        var result = await new ApplicationDataMigration().MigrateAsync(fixture.Paths, CancellationToken.None);

        StringAssert.Contains(result.Warning!, fixture.Paths.LegacySettings!);
        Assert.IsFalse(File.Exists(fixture.Paths.Settings));
        Assert.AreEqual("{bad-json", File.ReadAllText(fixture.Paths.LegacySettings!));
    }

    [TestMethod]
    public async Task CancellationLeavesLegacyAndNewLocationsUntouched()
    {
        using var fixture = new MigrationFixture();
        fixture.Write(Path.GetDirectoryName(fixture.Paths.LegacySettings!)!, "settings.json", """{"schemaVersion":1}""");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            new ApplicationDataMigration().MigrateAsync(fixture.Paths, cancellation.Token));

        Assert.IsFalse(Directory.Exists(Path.GetDirectoryName(fixture.Paths.Settings)));
        Assert.AreEqual("""{"schemaVersion":1}""", File.ReadAllText(fixture.Paths.LegacySettings!));
    }

    private sealed class MigrationFixture : IKnownFolderProvider, IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), $"rtti-migration-{Guid.NewGuid():N}");
        public MigrationFixture() => Paths = ApplicationPaths.Resolve(this);
        public ApplicationPaths Paths { get; }
        public string GetFolderPath(Environment.SpecialFolder folder) =>
            Path.Combine(_root, folder == Environment.SpecialFolder.MyDocuments ? "documents" : "local");
        public string Write(string directory, string name, string contents)
        {
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, name);
            File.WriteAllText(path, contents);
            return path;
        }
        public void Dispose()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
    }

    private sealed class InaccessibleLegacyFileSystem(string inaccessiblePath) : IApplicationFileSystem
    {
        public bool FileExists(string path) => false;
        public bool DirectoryExists(string path) => false;
        public bool DirectoryHasEntries(string path) => path == inaccessiblePath
            ? throw new UnauthorizedAccessException("Access denied")
            : false;
        public void CreateDirectory(string path) { }
        public Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken) =>
            Task.FromResult(string.Empty);
        public Task WriteAllTextAsync(string path, string contents, CancellationToken cancellationToken) =>
            Task.CompletedTask;
        public void MoveFile(string source, string destination, bool overwrite) { }
        public void DeleteFile(string path) { }
    }

    private sealed class PartiallyInaccessibleLegacyFileSystem(string populatedPath, string inaccessiblePath)
        : IApplicationFileSystem
    {
        public List<string> Probed { get; } = [];
        public bool FileExists(string path) => false;
        public bool DirectoryExists(string path) => false;
        public bool DirectoryHasEntries(string path)
        {
            Probed.Add(path);
            if (path == inaccessiblePath) throw new IOException("Probe failed");
            return path == populatedPath;
        }
        public void CreateDirectory(string path) { }
        public Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken) =>
            Task.FromResult(string.Empty);
        public Task WriteAllTextAsync(string path, string contents, CancellationToken cancellationToken) =>
            Task.CompletedTask;
        public void MoveFile(string source, string destination, bool overwrite) { }
        public void DeleteFile(string path) { }
    }
}
