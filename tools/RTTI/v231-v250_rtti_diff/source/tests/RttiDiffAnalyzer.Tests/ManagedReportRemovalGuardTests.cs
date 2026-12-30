using RttiDiffAnalyzer.Cli.Gui.Pages;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class ManagedReportRemovalGuardTests
{
    [TestMethod]
    public void Validate_accepts_existing_immediate_child_and_returns_canonical_path()
    {
        using var fixture = new GuardFixture();
        var report = fixture.CreateDirectory(Path.Combine("Reports", "report-a"));

        var result = new ManagedReportRemovalGuard().Validate(
            fixture.ReportsRoot + Path.DirectorySeparatorChar,
            report + Path.DirectorySeparatorChar);

        Assert.IsTrue(result.IsValid, result.ErrorMessage);
        Assert.AreEqual(Path.TrimEndingDirectorySeparator(Path.GetFullPath(report)), result.CanonicalDirectory);
        Assert.IsNull(result.ErrorMessage);
    }

    [TestMethod]
    public void Validate_rejects_reports_root_itself()
    {
        using var fixture = new GuardFixture();

        AssertRejected(new ManagedReportRemovalGuard().Validate(fixture.ReportsRoot, fixture.ReportsRoot));
    }

    [TestMethod]
    public void Validate_rejects_nested_child()
    {
        using var fixture = new GuardFixture();
        var nested = fixture.CreateDirectory(Path.Combine("Reports", "report-a", "nested"));

        AssertRejected(new ManagedReportRemovalGuard().Validate(fixture.ReportsRoot, nested));
    }

    [TestMethod]
    public void Validate_rejects_parent_traversal_and_sibling_prefix()
    {
        using var fixture = new GuardFixture();
        var outside = fixture.CreateDirectory("Outside");
        var sibling = fixture.CreateDirectory("Reports-Evil");
        var traversal = Path.Combine(fixture.ReportsRoot, "..", Path.GetFileName(outside));

        AssertRejected(new ManagedReportRemovalGuard().Validate(fixture.ReportsRoot, traversal));
        AssertRejected(new ManagedReportRemovalGuard().Validate(fixture.ReportsRoot, sibling));
    }

    [TestMethod]
    public void Validate_rejects_missing_directory()
    {
        using var fixture = new GuardFixture();
        var missing = Path.Combine(fixture.ReportsRoot, "missing-report");

        AssertRejected(new ManagedReportRemovalGuard().Validate(fixture.ReportsRoot, missing));
    }

    [TestMethod]
    public void Validate_rejects_reparse_target_root_or_ancestor_when_links_are_available()
    {
        using var fixture = new GuardFixture();
        var physicalTarget = fixture.CreateDirectory(Path.Combine("Physical", "report"));
        var targetLink = Path.Combine(fixture.ReportsRoot, "linked-report");
        if (!TestDirectoryLink.TryCreate(targetLink, physicalTarget, out var targetDiagnostic))
        {
            Assert.Inconclusive($"Directory links are unavailable on this runner: {targetDiagnostic}");
            return;
        }

        try
        {
            AssertRejected(new ManagedReportRemovalGuard().Validate(fixture.ReportsRoot, targetLink));
        }
        finally
        {
            Directory.Delete(targetLink);
        }

        var physicalRoot = fixture.CreateDirectory(Path.Combine("PhysicalRoot", "Reports"));
        fixture.CreateDirectory(Path.Combine("PhysicalRoot", "Reports", "report-a"));
        var rootLink = Path.Combine(fixture.Root, "ReportsAlias");
        if (!TestDirectoryLink.TryCreate(rootLink, physicalRoot, out var rootDiagnostic))
        {
            Assert.Inconclusive($"Directory links are unavailable on this runner: {rootDiagnostic}");
            return;
        }

        try
        {
            AssertRejected(new ManagedReportRemovalGuard().Validate(rootLink, Path.Combine(rootLink, "report-a")));
        }
        finally
        {
            Directory.Delete(rootLink);
        }

        var physicalParent = fixture.CreateDirectory(Path.Combine("PhysicalParent", "Library"));
        fixture.CreateDirectory(Path.Combine("PhysicalParent", "Library", "Reports", "report-a"));
        var ancestorLink = Path.Combine(fixture.Root, "LibraryAlias");
        if (!TestDirectoryLink.TryCreate(ancestorLink, physicalParent, out var ancestorDiagnostic))
        {
            Assert.Inconclusive($"Directory links are unavailable on this runner: {ancestorDiagnostic}");
            return;
        }

        try
        {
            var reportsRoot = Path.Combine(ancestorLink, "Reports");
            AssertRejected(new ManagedReportRemovalGuard().Validate(reportsRoot, Path.Combine(reportsRoot, "report-a")));
        }
        finally
        {
            Directory.Delete(ancestorLink);
        }
    }

    private static void AssertRejected(ReportRemovalValidation result)
    {
        Assert.IsFalse(result.IsValid);
        Assert.IsNull(result.CanonicalDirectory);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    private sealed class GuardFixture : IDisposable
    {
        public GuardFixture()
        {
            Root = Path.Combine(Path.GetTempPath(), $"rtti-report-removal-guard-{Guid.NewGuid():N}");
            ReportsRoot = CreateDirectory("Reports");
        }

        public string Root { get; }

        public string ReportsRoot { get; }

        public string CreateDirectory(string relativePath) =>
            Directory.CreateDirectory(Path.Combine(Root, relativePath)).FullName;

        public void Dispose()
        {
            if (Directory.Exists(Root)) Directory.Delete(Root, recursive: true);
        }
    }
}
