using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ReportDestinationPlannerTests
{
    private static readonly DateTimeOffset Timestamp = new(2026, 10, 27, 14, 35, 42, TimeSpan.Zero);

    [TestMethod]
    public void LabelsArePreferredAndTimestampIsStable()
    {
        var path = ReportDestinationPlanner.Suggest(
            State("old.zip", "2.31", "hash-old"),
            State("new.zip", "2.5", "hash-new"),
            Path.GetFullPath("Reports"), Timestamp);

        Assert.AreEqual(Path.Combine(Path.GetFullPath("Reports"), "2.31-to-2.5-20261027-143542"), path);
    }

    [DataTestMethod]
    [DataRow("<>:\"/\\|?* .", "old")]
    [DataRow("CON", "old")]
    [DataRow("nul.", "old")]
    [DataRow("   ", "old")]
    public void UnsafeEmptyAndReservedLabelsUseSafeFallback(string label, string expectedOld)
    {
        var path = ReportDestinationPlanner.Suggest(
            State("old.zip", label, "hash-old"),
            State("new.zip", "target", "hash-new"),
            Path.GetFullPath("Reports"), Timestamp);

        Assert.AreEqual($"{expectedOld}-to-target-20261027-143542", Path.GetFileName(path));
    }

    [TestMethod]
    public void UnicodeIsPreservedAndLongComponentsAreBounded()
    {
        var longLabel = "測試-" + new string('x', 500);

        var path = ReportDestinationPlanner.Suggest(
            State("old.zip", longLabel, "hash-old"),
            State("new.zip", "cible-é", "hash-new"),
            Path.GetFullPath("Reports"), Timestamp);

        var name = Path.GetFileName(path);
        StringAssert.StartsWith(name, "測試-");
        StringAssert.Contains(name, "-to-cible-é-");
        Assert.IsTrue(name.Length <= ReportDestinationPlanner.MaximumDirectoryNameLength);
    }

    [TestMethod]
    public void MissingLabelsUseSourceNamesAndEqualNamesRemainDeterministic()
    {
        var path = ReportDestinationPlanner.Suggest(
            State("Vanilla 2.5.zip", null, "hash-a"),
            State("Vanilla 2.5.zip", null, "hash-b"),
            Path.GetFullPath("Reports"), Timestamp);

        Assert.AreEqual("Vanilla 2.5-to-Vanilla 2.5-20261027-143542", Path.GetFileName(path));
    }

    [TestMethod]
    public void ExistingFileAndDirectoryCollisionsGetMonotonicSuffixWithoutOverwrite()
    {
        using var temp = new DestinationTemporaryDirectory();
        var desired = Path.Combine(temp.Path, "comparison");
        Directory.CreateDirectory(desired);
        File.WriteAllText(desired + "-2", "keep");

        var reserved = ReportDestinationPlanner.ReserveAvailablePath(desired);

        Assert.AreEqual(desired + "-3", reserved);
        Assert.IsTrue(Directory.Exists(reserved));
        Assert.AreEqual("keep", File.ReadAllText(desired + "-2"));
    }

    [TestMethod]
    public async Task SimultaneousReservationsNeverReturnTheSamePath()
    {
        using var temp = new DestinationTemporaryDirectory();
        var desired = Path.Combine(temp.Path, "comparison");

        var reservations = await Task.WhenAll(
            Task.Run(() => ReportDestinationPlanner.ReserveAvailablePath(desired)),
            Task.Run(() => ReportDestinationPlanner.ReserveAvailablePath(desired)));

        Assert.AreNotEqual(reservations[0], reservations[1]);
        Assert.IsTrue(reservations.All(Directory.Exists));
    }

    private static SourceCardState State(string displayName, string? label, string hash)
    {
        var identity = new InputIdentity(displayName, label, false, DumpSourceKind.Zip, null, hash, "red4-rttidumper-json-v1");
        return SourceCardState.Valid(1, Path.GetFullPath(displayName), label,
            SourceValidationResult.Valid(identity, new(1, 1, 1, 1)));
    }

    private sealed class DestinationTemporaryDirectory : IDisposable
    {
        public DestinationTemporaryDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rtti-destination-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose() => Directory.Delete(Path, recursive: true);
    }
}
