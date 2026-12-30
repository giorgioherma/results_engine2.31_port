using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Discovery;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reports;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class DashboardPresenterTests
{
    [TestMethod]
    public async Task SummarizesDumpsReportsAndLatestReportWithoutGameplayInference()
    {
        var view = new RecordingDashboardView();
        var dumps = new FakeDumpScanner([
            Candidate("valid.zip", DumpCandidateState.Valid),
            Candidate("invalid.zip", DumpCandidateState.Invalid),
        ]);
        var reports = new FakeReportScanner([
            Report("older", ReportIntegrityState.Valid, new DateTimeOffset(2026, 10, 20, 8, 0, 0, TimeSpan.Zero)),
            Report("latest", ReportIntegrityState.Corrupt, new DateTimeOffset(2026, 10, 27, 8, 0, 0, TimeSpan.Zero)),
        ]);
        var presenter = new DashboardPresenter("dumps", "reports", dumps, reports, view);

        await presenter.RefreshAsync(CancellationToken.None);

        Assert.AreEqual(2, view.State!.DumpCount);
        Assert.AreEqual(1, view.State.ValidDumpCount);
        Assert.AreEqual(2, view.State.ReportCount);
        Assert.AreEqual("latest", view.State.LatestReport!.DisplayName);
        Assert.AreEqual(ReportIntegrityState.Corrupt, view.State.LatestReport.Integrity);
        Assert.IsFalse(view.State.ShowNoDumpAction);
        Assert.IsFalse(view.State.CanStartComparison,
            "One valid dump cannot form an Old/New comparison pair.");
    }

    [TestMethod]
    public async Task NoDumpsProducesAnExplicitActionableState()
    {
        var view = new RecordingDashboardView();
        var presenter = new DashboardPresenter("dumps", "reports", new FakeDumpScanner([]), new FakeReportScanner([]), view);

        await presenter.RefreshAsync(CancellationToken.None);

        Assert.IsTrue(view.State!.ShowNoDumpAction);
        Assert.IsFalse(view.State.CanStartComparison);
        StringAssert.Contains(view.State.Message, "Open dumps folder");
    }

    [TestMethod]
    public async Task TwoValidDumpsEnableDashboardComparison()
    {
        var view = new RecordingDashboardView();
        var presenter = new DashboardPresenter("dumps", "reports", new FakeDumpScanner([
            Candidate("old.zip", DumpCandidateState.Valid),
            Candidate("new.zip", DumpCandidateState.Valid),
        ]), new FakeReportScanner([]), view);

        await presenter.RefreshAsync(CancellationToken.None);

        Assert.IsTrue(view.State!.CanStartComparison);
    }

    [TestMethod]
    public async Task DuplicateDumpDoesNotCountAsSecondComparisonSource()
    {
        var view = new RecordingDashboardView();
        var presenter = new DashboardPresenter("dumps", "reports", new FakeDumpScanner([
            Candidate("old.zip", DumpCandidateState.Valid),
            Candidate("copy.zip", DumpCandidateState.Duplicate),
        ]), new FakeReportScanner([]), view);

        await presenter.RefreshAsync(CancellationToken.None);

        Assert.AreEqual(1, view.State!.ValidDumpCount);
        Assert.IsFalse(view.State.CanStartComparison);
        StringAssert.Contains(view.State.Message, "duplicate");
    }

    private static DumpCandidate Candidate(string name, DumpCandidateState state) =>
        new(Path.GetFullPath(name), name, DumpSourceKind.Zip, 0, state, state == DumpCandidateState.Valid ? null : "invalid");

    private static ReportDescriptor Report(string name, ReportIntegrityState state, DateTimeOffset generated) =>
        new(Path.GetFullPath(name), name, state, [], [], GeneratedAtUtc: generated);

    private sealed class RecordingDashboardView : IDashboardView
    {
        public DashboardViewState? State { get; private set; }
        public void Render(DashboardViewState state) => State = state;
    }

    private sealed class FakeDumpScanner(IReadOnlyList<DumpCandidate> candidates) : IDumpLibraryScanner
    {
        public Task<IReadOnlyList<DumpCandidate>> ScanAsync(string dumpsRoot, CancellationToken cancellationToken) =>
            Task.FromResult(candidates);
    }

    private sealed class FakeReportScanner(IReadOnlyList<ReportDescriptor> reports) : IReportCatalogScanner
    {
        public Task<IReadOnlyList<ReportDescriptor>> ScanAsync(string reportsRoot, CancellationToken cancellationToken) =>
            Task.FromResult(reports);
    }
}
