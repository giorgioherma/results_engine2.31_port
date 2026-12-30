using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Gui.SourceEvidence;
using RttiDiffAnalyzer.Discovery;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class GuiSourceCandidateProviderTests
{
    [TestMethod]
    public async Task SearchesOnlyManagedApprovedAndExplicitLocations()
    {
        using var fixture = new TemporaryDirectory();
        var managed = fixture.CreateDirectory("managed");
        var approved = fixture.CreateDirectory("approved");
        var explicitPath = fixture.CreateDirectory("explicit");
        var unrelated = fixture.CreateDirectory("unrelated");
        var scanned = new List<string>();
        var provider = new GuiSourceCandidateProvider(
            new ApplicationPaths(fixture.Path, managed, fixture.CreateDirectory("reports"),
                Path.Combine(fixture.Path, "settings.json"), fixture.CreateDirectory("logs")),
            (root, _) =>
            {
                scanned.Add(root);
                IReadOnlyList<DumpCandidate> candidates =
                [new(Path.Combine(root, "candidate"), "candidate", DumpSourceKind.Directory, 0,
                    DumpCandidateState.Valid, null)];
                return Task.FromResult(candidates);
            });

        var result = await provider.DiscoverAsync(
            new GuiSettings { AdditionalAllowedRoots = [approved, approved] }, explicitPath,
            CancellationToken.None);

        CollectionAssert.AreEquivalent(new[] { Path.GetFullPath(managed), Path.GetFullPath(approved) }, scanned);
        CollectionAssert.Contains(result.ToArray(), Path.GetFullPath(explicitPath));
        Assert.IsFalse(result.Any(path => path.StartsWith(unrelated, StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public async Task IgnoresInvalidCandidatesAndMissingApprovedRoots()
    {
        using var fixture = new TemporaryDirectory();
        var managed = fixture.CreateDirectory("managed");
        var missing = Path.Combine(fixture.Path, "missing");
        var provider = new GuiSourceCandidateProvider(
            new ApplicationPaths(fixture.Path, managed, fixture.CreateDirectory("reports"),
                Path.Combine(fixture.Path, "settings.json"), fixture.CreateDirectory("logs")),
            (root, _) => Task.FromResult<IReadOnlyList<DumpCandidate>>(
            [
                new(Path.Combine(root, "valid"), "valid", DumpSourceKind.Directory, 0,
                    DumpCandidateState.Valid, null),
                new(Path.Combine(root, "invalid"), "invalid", DumpSourceKind.Directory, 0,
                    DumpCandidateState.Invalid, "bad"),
                new(Path.Combine(root, "duplicate"), "duplicate", DumpSourceKind.Directory, 0,
                    DumpCandidateState.Duplicate, "duplicate"),
            ]));

        var result = await provider.DiscoverAsync(
            new GuiSettings { AdditionalAllowedRoots = [missing] }, null, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { Path.Combine(managed, "valid") }, result.ToArray());
    }

    [TestMethod]
    public async Task UsesConfiguredManagedRootInsteadOfDefaultRoot()
    {
        using var fixture = new TemporaryDirectory();
        var managed = fixture.CreateDirectory("managed");
        var custom = fixture.CreateDirectory("custom");
        var scanned = new List<string>();
        var provider = new GuiSourceCandidateProvider(
            new ApplicationPaths(fixture.Path, managed, fixture.CreateDirectory("reports"),
                Path.Combine(fixture.Path, "settings.json"), fixture.CreateDirectory("logs")),
            (root, _) =>
            {
                scanned.Add(root);
                return Task.FromResult<IReadOnlyList<DumpCandidate>>([]);
            });

        await provider.DiscoverAsync(new GuiSettings { CustomDumpsRoot = custom }, null, CancellationToken.None);

        CollectionAssert.AreEqual(new[] { Path.GetFullPath(custom) }, scanned);
    }

    private sealed class TemporaryDirectory : IDisposable
    {
        public TemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-gui-evidence-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public string CreateDirectory(string relativePath)
        {
            var path = System.IO.Path.Combine(Path, relativePath);
            Directory.CreateDirectory(path);
            return path;
        }

        public void Dispose()
        {
            try { Directory.Delete(Path, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
