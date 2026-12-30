using RttiDiffAnalyzer.Cli.Gui;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ApplicationPathsTests
{
    [TestMethod]
    public void ResolveUsesSuppliedKnownFoldersAndLiteralProductSubpaths()
    {
        var documents = Path.GetFullPath(Path.Combine("profile", "Documents-localized"));
        var localAppData = Path.GetFullPath(Path.Combine("profile", "LocalAppData"));

        var paths = ApplicationPaths.Resolve(new FakeKnownFolders(documents, localAppData));

        Assert.AreEqual(Path.Combine(documents, "DShadow", "RTTI Diff Explorer"), paths.DataRoot);
        Assert.AreEqual(Path.Combine(paths.DataRoot, "Dumps"), paths.Dumps);
        Assert.AreEqual(Path.Combine(paths.DataRoot, "Reports"), paths.Reports);
        var localRoot = Path.Combine(localAppData, "DShadow", "RTTI Diff Explorer");
        Assert.AreEqual(Path.Combine(localRoot, "settings.json"), paths.Settings);
        Assert.AreEqual(Path.Combine(localRoot, "Logs"), paths.Logs);
        var legacyRoot = Path.Combine(documents, "DShadow", "RTTI Diff Analyzer");
        Assert.AreEqual(legacyRoot, paths.LegacyDataRoot);
        Assert.AreEqual(Path.Combine(legacyRoot, "Dumps"), paths.LegacyDumps);
        Assert.AreEqual(Path.Combine(legacyRoot, "Reports"), paths.LegacyReports);
        var legacyLocalRoot = Path.Combine(localAppData, "DShadow", "RTTI Diff Analyzer");
        Assert.AreEqual(Path.Combine(legacyLocalRoot, "settings.json"), paths.LegacySettings);
        Assert.AreEqual(Path.Combine(legacyLocalRoot, "Logs"), paths.LegacyLogs);
    }

    [DataTestMethod]
    [DataRow(true, false, "Documents")]
    [DataRow(false, true, "LocalApplicationData")]
    public void ResolveRejectsEmptyKnownFolders(bool emptyDocuments, bool emptyLocalAppData, string expectedName)
    {
        var exception = Assert.ThrowsException<ApplicationPathException>(() => ApplicationPaths.Resolve(
            new FakeKnownFolders(emptyDocuments ? " " : "documents", emptyLocalAppData ? "" : "local")));

        StringAssert.Contains(exception.Message, expectedName);
    }

    [TestMethod]
    public void EnsureManagedFoldersIsIdempotentAndCreatesOnlyManagedRoots()
    {
        var paths = ApplicationPaths.Resolve(new FakeKnownFolders("documents", "local"));
        var fileSystem = new RecordingApplicationFileSystem();

        paths.EnsureManagedFolders(fileSystem);
        paths.EnsureManagedFolders(fileSystem);

        CollectionAssert.AreEquivalent(
            new[] { paths.DataRoot, paths.Dumps, paths.Reports },
            fileSystem.CreatedDirectories.ToArray());
    }

    [TestMethod]
    public void EnsureManagedFoldersWrapsUnauthorizedAccessWithExactPath()
    {
        var paths = ApplicationPaths.Resolve(new FakeKnownFolders("documents", "local"));
        var fileSystem = new RecordingApplicationFileSystem { UnauthorizedPath = paths.Dumps };

        var exception = Assert.ThrowsException<ApplicationPathException>(() => paths.EnsureManagedFolders(fileSystem));

        Assert.AreEqual(paths.Dumps, exception.Path);
        Assert.IsInstanceOfType<UnauthorizedAccessException>(exception.InnerException);
    }

    [TestMethod]
    public void WorkspacePathResolverUsesDefaultOrNormalizedCustomDumpsRoot()
    {
        var paths = ApplicationPaths.Resolve(new FakeKnownFolders("documents", "local"));

        Assert.AreEqual(paths.Dumps, WorkspacePathResolver.GetDumpsRoot(paths, GuiSettings.Default));

        var settings = GuiSettings.Default with { CustomDumpsRoot = Path.Combine("custom", "..", "library") };
        Assert.AreEqual(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath("library")),
            WorkspacePathResolver.GetDumpsRoot(paths, settings));
    }

    private sealed class FakeKnownFolders(string documents, string localAppData) : IKnownFolderProvider
    {
        public string GetFolderPath(Environment.SpecialFolder folder) => folder switch
        {
            Environment.SpecialFolder.MyDocuments => documents,
            Environment.SpecialFolder.LocalApplicationData => localAppData,
            _ => throw new ArgumentOutOfRangeException(nameof(folder)),
        };
    }
}
