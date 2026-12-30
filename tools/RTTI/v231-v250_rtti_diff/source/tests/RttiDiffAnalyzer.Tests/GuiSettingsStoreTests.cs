using System.Text.Json;
using RttiDiffAnalyzer.Cli;
using RttiDiffAnalyzer.Cli.Gui;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class GuiSettingsStoreTests
{
    [TestMethod]
    public async Task MissingSettingsReturnDefaultsWithoutWarning()
    {
        var fileSystem = new RecordingApplicationFileSystem();
        var result = await new GuiSettingsStore(fileSystem).LoadAsync("settings.json", CancellationToken.None);

        Assert.AreEqual(GuiSettings.CurrentSchemaVersion, result.Settings.SchemaVersion);
        Assert.AreEqual(0, result.Settings.RecentSources.Count);
        Assert.IsNull(result.Warning);
    }

    [DataTestMethod]
    [DataRow("{not-json")]
    [DataRow("{\"schemaVersion\":99,\"recentSources\":[]}")]
    public async Task MalformedOrUnsupportedSettingsFallBackWithWarning(string json)
    {
        var fileSystem = new RecordingApplicationFileSystem();
        fileSystem.Files["settings.json"] = json;

        var result = await new GuiSettingsStore(fileSystem).LoadAsync("settings.json", CancellationToken.None);

        Assert.AreEqual(GuiSettings.Default, result.Settings);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Warning));
    }

    [TestMethod]
    public async Task UnknownFieldsAreIgnored()
    {
        var fileSystem = new RecordingApplicationFileSystem();
        fileSystem.Files["settings.json"] = """
            {"schemaVersion":2,"recentSources":[],"format":"Html","openAfterRun":true,"futureField":{"x":1}}
            """;

        var result = await new GuiSettingsStore(fileSystem).LoadAsync("settings.json", CancellationToken.None);

        Assert.IsNull(result.Warning);
        Assert.AreEqual(CliReportFormat.Html, result.Settings.Format);
        Assert.IsTrue(result.Settings.OpenAfterRun);
    }


    [TestMethod]
    public async Task SchemaOneIsUpgradedAtomicallyWithoutLosingPreferences()
    {
        var fileSystem = new RecordingApplicationFileSystem();
        fileSystem.Files["settings.json"] = """
            {"schemaVersion":1,"recentSources":[{"path":"dump","declaredLabel":"Vanilla"}],"format":"Json","lastOutputParent":"reports","openAfterRun":true}
            """;

        var result = await new GuiSettingsStore(fileSystem).LoadAsync("settings.json", CancellationToken.None);

        Assert.IsNull(result.Warning);
        Assert.AreEqual(3, result.Settings.SchemaVersion);
        Assert.AreEqual(CliReportFormat.Json, result.Settings.Format);
        Assert.IsTrue(result.Settings.OpenAfterRun);
        Assert.AreEqual("reports", result.Settings.LastOutputParent);
        Assert.AreEqual(Path.GetFullPath("dump"), result.Settings.RecentSources.Single().Path);
        Assert.AreEqual("Vanilla", result.Settings.RecentSources.Single().DeclaredLabel);
        Assert.AreEqual(0, result.Settings.AdditionalAllowedRoots.Count);
        using var document = JsonDocument.Parse(fileSystem.Files["settings.json"]);
        Assert.AreEqual(3, document.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.AreNotEqual("settings.json", fileSystem.LastWritePath);
        Assert.IsTrue(fileSystem.LastMoveOverwrite);
        Assert.IsFalse(fileSystem.Files.ContainsKey(fileSystem.LastWritePath!));
    }

    [TestMethod]
    public async Task AllowedRootsRoundTripAsNormalizedCaseInsensitiveDistinctFullPaths()
    {
        var fileSystem = new RecordingApplicationFileSystem();
        var expectedRoot = Path.GetFullPath("allowed");
        var settings = GuiSettings.Default with
        {
            AdditionalAllowedRoots = new[] { "  allowed  ", expectedRoot.ToUpperInvariant() + Path.DirectorySeparatorChar,
                Path.Combine("child", "..", "allowed"), "", "bad\0path", "other" },
        };
        var store = new GuiSettingsStore(fileSystem);

        await store.SaveAsync("settings.json", settings, CancellationToken.None);
        var result = await store.LoadAsync("settings.json", CancellationToken.None);

        CollectionAssert.AreEqual(new[] { expectedRoot, Path.GetFullPath("other") },
            result.Settings.AdditionalAllowedRoots.ToArray());
        Assert.IsNull(result.Warning);
    }

    [TestMethod]
    public async Task SchemaTwoLoadNormalizesAllowedRootsAndHandlesNullCollections()
    {
        var fileSystem = new RecordingApplicationFileSystem();
        fileSystem.Files["settings.json"] = """
            {"schemaVersion":2,"additionalAllowedRoots":["allowed","ALLOWED/"],"recentSources":null}
            """;
        var result = await new GuiSettingsStore(fileSystem).LoadAsync("settings.json", CancellationToken.None);

        CollectionAssert.AreEqual(new[] { Path.GetFullPath("allowed") }, result.Settings.AdditionalAllowedRoots.ToArray());
        Assert.AreEqual(0, result.Settings.RecentSources.Count);
        Assert.IsNull(result.Warning);
        Assert.IsNull(result.Settings.CustomDumpsRoot);
    }

    [TestMethod]
    public async Task SchemaThreeNormalizesCustomDumpsRootWithoutProbingIt()
    {
        var fileSystem = new RecordingApplicationFileSystem();
        fileSystem.Files["settings.json"] = """
            {"schemaVersion":3,"customDumpsRoot":"managed/../custom-dumps"}
            """;

        var result = await new GuiSettingsStore(fileSystem).LoadAsync("settings.json", CancellationToken.None);

        Assert.AreEqual(Path.TrimEndingDirectorySeparator(Path.GetFullPath("custom-dumps")), result.Settings.CustomDumpsRoot);
        Assert.IsNull(result.Warning);
        Assert.AreEqual(0, fileSystem.CreatedDirectories.Count);
    }

    [TestMethod]
    public async Task InvalidCustomDumpsRootIsIgnoredWithWarning()
    {
        var fileSystem = new RecordingApplicationFileSystem();
        fileSystem.Files["settings.json"] = """
            {"schemaVersion":3,"customDumpsRoot":"bad\u0000path"}
            """;

        var result = await new GuiSettingsStore(fileSystem).LoadAsync("settings.json", CancellationToken.None);

        Assert.IsNull(result.Settings.CustomDumpsRoot);
        StringAssert.Contains(result.Warning!, "dump library");
    }

    [TestMethod]
    public void RecentSourcesAreDeduplicatedMostRecentFirstAndBoundedToTen()
    {
        var settings = GuiSettings.Default;
        for (var index = 0; index < 12; index++)
        {
            settings = settings.WithRecentSource(Path.GetFullPath($"dump-{index}"), $"label-{index}");
        }

        settings = settings.WithRecentSource(Path.GetFullPath("dump-5"), "updated");

        Assert.AreEqual(10, settings.RecentSources.Count);
        Assert.AreEqual(Path.GetFullPath("dump-5"), settings.RecentSources[0].Path);
        Assert.AreEqual("updated", settings.RecentSources[0].DeclaredLabel);
        Assert.AreEqual(1, settings.RecentSources.Count(source =>
            string.Equals(source.Path, Path.GetFullPath("dump-5"), StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public async Task SaveUsesSameDirectoryTemporaryFileAndAtomicOverwriteMove()
    {
        var fileSystem = new RecordingApplicationFileSystem();
        var settingsPath = Path.GetFullPath(Path.Combine("state", "settings.json"));

        await new GuiSettingsStore(fileSystem).SaveAsync(settingsPath, GuiSettings.Default, CancellationToken.None);

        Assert.AreEqual(Path.GetDirectoryName(settingsPath), Path.GetDirectoryName(fileSystem.LastWritePath));
        Assert.AreNotEqual(settingsPath, fileSystem.LastWritePath);
        Assert.AreEqual(settingsPath, fileSystem.LastMoveDestination);
        Assert.IsTrue(fileSystem.LastMoveOverwrite);
        Assert.IsFalse(fileSystem.Files.ContainsKey(fileSystem.LastWritePath!));
        Assert.IsTrue(fileSystem.Files.ContainsKey(settingsPath));
    }

    [TestMethod]
    public async Task FailedSchemaUpgradeKeepsOriginalFileAndReturnsLoadedPreferencesWithWarning()
    {
        var fileSystem = new RecordingApplicationFileSystem { MoveFailure = new IOException("replacement denied") };
        const string original = """{"schemaVersion":1,"format":"Html","openAfterRun":true}""";
        fileSystem.Files["settings.json"] = original;

        var result = await new GuiSettingsStore(fileSystem).LoadAsync("settings.json", CancellationToken.None);

        Assert.AreEqual(original, fileSystem.Files["settings.json"]);
        Assert.AreEqual(CliReportFormat.Html, result.Settings.Format);
        Assert.IsTrue(result.Settings.OpenAfterRun);
        Assert.AreEqual(3, result.Settings.SchemaVersion);
        StringAssert.Contains(result.Warning!, "replacement denied");
        Assert.AreEqual(1, fileSystem.Files.Count);
    }

    [TestMethod]
    public async Task CancellationAfterTemporaryWritePreservesOriginalAndCleansTemporaryFile()
    {
        using var cancellation = new CancellationTokenSource();
        var fileSystem = new RecordingApplicationFileSystem { AfterWrite = cancellation.Cancel };
        fileSystem.Files["settings.json"] = "original";

        await Assert.ThrowsExceptionAsync<OperationCanceledException>(() =>
            new GuiSettingsStore(fileSystem).SaveAsync("settings.json", GuiSettings.Default, cancellation.Token));

        Assert.AreEqual("original", fileSystem.Files["settings.json"]);
        Assert.AreEqual(1, fileSystem.Files.Count);
        Assert.IsNull(fileSystem.LastMoveDestination);
    }

    [TestMethod]
    public async Task SerializedSettingsContainOnlyBoundedPreferencesAndNoDumpOrReportContent()
    {
        var fileSystem = new RecordingApplicationFileSystem();
        var settings = GuiSettings.Default with
        {
            LastOutputParent = "reports",
            Format = CliReportFormat.Json,
            OpenAfterRun = true,
        };
        settings = settings.WithRecentSource(Path.GetFullPath("dump"), "Vanilla");

        await new GuiSettingsStore(fileSystem).SaveAsync("settings.json", settings, CancellationToken.None);
        using var document = JsonDocument.Parse(fileSystem.Files["settings.json"]);
        var names = document.RootElement.EnumerateObject().Select(property => property.Name).ToArray();

        CollectionAssert.AreEquivalent(
            new[] { "schemaVersion", "recentSources", "lastOutputParent", "format", "openAfterRun", "additionalAllowedRoots", "customDumpsRoot" }, names);
        var raw = document.RootElement.GetRawText();
        Assert.IsFalse(raw.Contains("rttiContent", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(raw.Contains("reportData", StringComparison.OrdinalIgnoreCase));
    }
}

internal sealed class RecordingApplicationFileSystem : IApplicationFileSystem
{
    public Dictionary<string, string> Files { get; } = new(StringComparer.OrdinalIgnoreCase);
    public HashSet<string> CreatedDirectories { get; } = new(StringComparer.OrdinalIgnoreCase);
    public string? UnauthorizedPath { get; init; }
    public string? LastWritePath { get; private set; }
    public string? LastMoveDestination { get; private set; }
    public bool LastMoveOverwrite { get; private set; }
    public IOException? MoveFailure { get; init; }
    public Action? AfterWrite { get; init; }
    public Action<string, string>? BeforeMove { get; init; }

    public bool FileExists(string path) => Files.ContainsKey(path);

    public bool DirectoryExists(string path) => CreatedDirectories.Contains(path);

    public bool DirectoryHasEntries(string path)
    {
        var prefix = Path.TrimEndingDirectorySeparator(path) + Path.DirectorySeparatorChar;
        return Files.Keys.Any(candidate => candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) ||
               CreatedDirectories.Any(candidate =>
                   !string.Equals(candidate, path, StringComparison.OrdinalIgnoreCase) &&
                   candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    public void CreateDirectory(string path)
    {
        if (string.Equals(path, UnauthorizedPath, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("denied");
        }
        CreatedDirectories.Add(path);
    }

    public Task<string> ReadAllTextAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Files[path]);
    }

    public Task WriteAllTextAsync(string path, string contents, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        LastWritePath = path;
        Files[path] = contents;
        AfterWrite?.Invoke();
        return Task.CompletedTask;
    }

    public void MoveFile(string source, string destination, bool overwrite)
    {
        LastMoveDestination = destination;
        LastMoveOverwrite = overwrite;
        BeforeMove?.Invoke(source, destination);
        if (MoveFailure is not null) throw MoveFailure;
        if (!overwrite && Files.ContainsKey(destination)) throw new IOException("Destination already exists.");
        Files[destination] = Files[source];
        Files.Remove(source);
    }

    public void DeleteFile(string path) => Files.Remove(path);
}
