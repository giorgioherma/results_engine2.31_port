using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Cli.Gui.SourceEvidence;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;
using RttiDiffAnalyzer.Reports;
using RttiDiffAnalyzer.SourceEvidence;

namespace RttiDiffAnalyzer.Tests;

[TestClass]
public sealed class SourceEvidencePresenterTests
{
    [TestMethod]
    public async Task PassesOnlyDiscoveredCandidatesAndExplicitPathToVerifiedResolver()
    {
        using var fixture = new ReportFixture();
        var report = await ReportAsync(fixture, Change("selected"));
        var candidates = new RecordingCandidateProvider(["managed", "approved"]);
        var resolver = new RecordingResolver();
        var view = new RecordingEvidenceView();
        var presenter = new SourceEvidencePresenter(candidates, resolver, view);

        await presenter.LoadAsync(new ExploreSelection(report, report.Changes[0], report.Changes),
            SourceEvidenceMode.Compare, "explicit", CancellationToken.None);

        Assert.AreEqual(2, resolver.Requests.Count);
        Assert.IsTrue(resolver.Requests.All(request => request.CandidatePaths.SequenceEqual(new[] { "managed", "approved" })));
        Assert.IsTrue(resolver.Requests.All(request => request.ExplicitPath == "explicit"));
        Assert.AreEqual(SourceEvidenceMode.Compare, view.State!.Mode);
    }

    [TestMethod]
    public async Task AStaleLoadCannotReplaceANewerSelection()
    {
        using var fixture = new ReportFixture();
        var first = Change("first");
        var second = Change("second");
        var report = await ReportAsync(fixture, first, second);
        var resolver = new GateResolver();
        var view = new RecordingEvidenceView();
        var presenter = new SourceEvidencePresenter(new RecordingCandidateProvider([]), resolver, view);

        var stale = presenter.LoadAsync(new ExploreSelection(report, first, report.Changes),
            SourceEvidenceMode.New, null, CancellationToken.None);
        await resolver.FirstStarted.Task;
        var current = presenter.LoadAsync(new ExploreSelection(report, second, report.Changes),
            SourceEvidenceMode.New, null, CancellationToken.None);
        resolver.ReleaseFirst.TrySetResult();
        await Task.WhenAll(stale, current);

        Assert.AreEqual("second", view.State!.Selection.Change.Id);
        Assert.AreEqual(2L, view.State.Generation);
    }

    [TestMethod]
    public async Task MismatchedSourceRetainsDeltasAndOffersLocate()
    {
        using var fixture = new ReportFixture();
        var change = Change("selected") with { Deltas = [new("type", "Int32", "Float")] };
        var report = await ReportAsync(fixture, change);
        var resolver = new RecordingResolver(SourceLocationState.SourceChanged);
        var view = new RecordingEvidenceView();
        var presenter = new SourceEvidencePresenter(new RecordingCandidateProvider([]), resolver, view);

        await presenter.LoadAsync(new ExploreSelection(report, change, report.Changes),
            SourceEvidenceMode.Old, null, CancellationToken.None);

        Assert.IsTrue(view.State!.CanLocateOld);
        Assert.AreEqual("Int32", view.State.Selection.Change.Deltas[0].OldValue);
        Assert.AreEqual(SourceLocationState.SourceChanged, view.State.Old!.State);
    }

    private static ClassifiedChange Change(string id) => new(id, $"class:{id}", RttiEntityKind.Class,
        ChangeKind.Modified, ChangeSeverity.ReviewRequired, ChangeConfidence.High, "RULE", "Reason", [], []);

    private static async Task<CanonicalReport> ReportAsync(ReportFixture fixture, params ClassifiedChange[] changes)
    {
        var context = ReportTestData.Context() with { Changes = changes, Summary = DiffSummary.Create(changes) };
        var directory = await fixture.CreateAsync(Guid.NewGuid().ToString("N"), context);
        return await new CanonicalReportReader().ReadAsync(directory, CancellationToken.None);
    }

    private sealed class RecordingCandidateProvider(IReadOnlyList<string> paths) : IGuiSourceCandidateProvider
    {
        public Task<IReadOnlyList<string>> DiscoverAsync(GuiSettings settings, string? explicitPath,
            CancellationToken cancellationToken) => Task.FromResult(paths);
    }

    private sealed class RecordingResolver(SourceLocationState state = SourceLocationState.Exact) : ISourceEvidenceResolver
    {
        public List<SourceEvidenceRequest> Requests { get; } = [];

        public Task<SourceEvidenceResult> ResolveAsync(SourceEvidenceRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(Result(request, state));
        }
    }

    private sealed class GateResolver : ISourceEvidenceResolver
    {
        private int _calls;
        public TaskCompletionSource FirstStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource ReleaseFirst { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<SourceEvidenceResult> ResolveAsync(SourceEvidenceRequest request,
            CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _calls) == 1)
            {
                FirstStarted.TrySetResult();
                await ReleaseFirst.Task;
            }
            return Result(request, SourceLocationState.Exact);
        }
    }

    private static SourceEvidenceResult Result(SourceEvidenceRequest request, SourceLocationState state) =>
        new(state, request.Side, "rtti.json", state == SourceLocationState.Exact
                ? new SourceRange("/classes/0", 1, 1, 1, 3) : null,
            state == SourceLocationState.Exact ? "{}"u8.ToArray() : null,
            request.ExpectedSource.ContentHash, request.ExpectedSource.ContentHash, state.ToString());

    private sealed class RecordingEvidenceView : ISourceEvidenceView
    {
        public SourceEvidenceViewState? State { get; private set; }
        public void Render(SourceEvidenceViewState state) => State = state;
    }
}
