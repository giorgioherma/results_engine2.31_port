using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Mcp;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class AllowedRootRegistryTests
{
    [TestMethod]
    public void ManagedAndAdditionalRootsAllowExistingChildrenWithCanonicalVariants()
    {
        using var temp = new RegistryTemporaryDirectory();
        var paths = temp.Paths();
        var additional = temp.CreateDirectory("External");
        var dump = temp.CreateFile(Path.Combine("Dumps", "snapshot.zip"));
        var report = temp.CreateDirectory(Path.Combine("Reports", "report-a"));
        var externalDump = temp.CreateFile(Path.Combine("External", "other.zip"));
        var registry = AllowedRootRegistry.Create(paths, new GuiSettings
        {
            AdditionalAllowedRoots = new[] { additional + Path.DirectorySeparatorChar },
        });

        Assert.IsTrue(registry.TryResolveExistingPath(dump, out var resolvedDump));
        Assert.AreEqual(Path.GetFullPath(dump), resolvedDump);
        Assert.IsTrue(registry.TryResolveExistingPath(report + Path.DirectorySeparatorChar, out var resolvedReport));
        Assert.AreEqual(Path.TrimEndingDirectorySeparator(Path.GetFullPath(report)), resolvedReport);
        Assert.IsTrue(registry.TryResolveExistingPath(externalDump, out _));

        if (OperatingSystem.IsWindows())
        {
            Assert.IsTrue(registry.TryResolveExistingPath(SwapDriveLetterCase(dump), out _));
        }
    }

    [TestMethod]
    public void PrefixCollisionsTraversalAndMissingPathsAreRejected()
    {
        using var temp = new RegistryTemporaryDirectory();
        var paths = temp.Paths();
        var registry = AllowedRootRegistry.Create(paths, GuiSettings.Default);
        var sibling = temp.CreateFile(Path.Combine("Dumps-Evil", "snapshot.zip"));
        var outside = temp.CreateFile(Path.Combine("Outside", "snapshot.zip"));
        var traversal = Path.Combine(paths.Dumps, "..", "Outside", "snapshot.zip");
        var missing = Path.Combine(paths.Dumps, "missing.zip");

        Assert.IsFalse(registry.TryResolveExistingPath(sibling, out _));
        Assert.IsFalse(registry.TryResolveExistingPath(traversal, out _));
        Assert.IsFalse(registry.TryResolveExistingPath(outside, out _));
        Assert.IsFalse(registry.TryResolveExistingPath(missing, out _));
    }

    [TestMethod]
    public void ReparsePointEscapeIsRejectedWhenLinksAreAvailable()
    {
        using var temp = new RegistryTemporaryDirectory();
        var paths = temp.Paths();
        var outside = temp.CreateDirectory("Outside");
        temp.CreateFile(Path.Combine("Outside", "snapshot.zip"));
        var link = Path.Combine(paths.Dumps, "linked-outside");
        try
        {
            Directory.CreateSymbolicLink(link, outside);
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            Assert.Inconclusive($"Symbolic links are unavailable on this runner: {exception.Message}");
            return;
        }

        var registry = AllowedRootRegistry.Create(paths, GuiSettings.Default);
        Assert.IsFalse(registry.TryResolveExistingPath(Path.Combine(link, "snapshot.zip"), out _));
    }

    [TestMethod]
    public void ApprovedRootBelowReparsePointAncestorIsRejectedWhenLinksAreAvailable()
    {
        using var temp = new RegistryTemporaryDirectory();
        var paths = temp.Paths();
        var physicalRoot = temp.CreateDirectory(Path.Combine("Physical", "library"));
        var physicalDump = temp.CreateFile(Path.Combine("Physical", "library", "snapshot.zip"));
        var alias = Path.Combine(temp.Root, "alias");
        if (!TestDirectoryLink.TryCreate(alias, Path.GetDirectoryName(physicalRoot)!, out var diagnostic))
        {
            Assert.Inconclusive($"Directory links are unavailable on this runner: {diagnostic}");
            return;
        }

        try
        {
            var approvedRoot = Path.Combine(alias, "library");
            var registry = AllowedRootRegistry.Create(paths, new GuiSettings
            {
                AdditionalAllowedRoots = [approvedRoot],
            });

            Assert.IsFalse(registry.TryResolveExistingPath(Path.Combine(approvedRoot, Path.GetFileName(physicalDump)), out _));
        }
        finally
        {
            Directory.Delete(alias);
        }
    }

    private static string SwapDriveLetterCase(string path)
    {
        if (path.Length < 2 || path[1] != ':') return path;
        var drive = char.IsUpper(path[0]) ? char.ToLowerInvariant(path[0]) : char.ToUpperInvariant(path[0]);
        return drive + path[1..];
    }

    private sealed class RegistryTemporaryDirectory : IDisposable
    {
        public RegistryTemporaryDirectory()
        {
            Root = Path.Combine(Path.GetTempPath(), $"rtti-mcp-roots-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }

        public ApplicationPaths Paths()
        {
            var data = CreateDirectory("Data");
            var dumps = CreateDirectory("Dumps");
            var reports = CreateDirectory("Reports");
            return new(data, dumps, reports, Path.Combine(Root, "settings.json"), Path.Combine(Root, "Logs"));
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

        public void Dispose()
        {
            if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
        }
    }
}
