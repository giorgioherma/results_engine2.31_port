using RttiDiffAnalyzer.Discovery;
using RttiDiffAnalyzer.Reports;

namespace RttiDiffAnalyzer.Cli.Gui.Pages;

public sealed record DashboardLatestReport(string DisplayName, ReportIntegrityState Integrity, DateTimeOffset? GeneratedAtUtc);

public sealed record DashboardViewState(
    int DumpCount,
    int ValidDumpCount,
    int ReportCount,
    DashboardLatestReport? LatestReport,
    bool ShowNoDumpAction,
    bool CanStartComparison,
    string Message);

public interface IDashboardView { void Render(DashboardViewState state); }

public interface IReportCatalogScanner
{
    Task<IReadOnlyList<ReportDescriptor>> ScanAsync(string reportsRoot, CancellationToken cancellationToken);
}

public sealed class ReportCatalogScanner : IReportCatalogScanner
{
    public Task<IReadOnlyList<ReportDescriptor>> ScanAsync(string reportsRoot, CancellationToken cancellationToken) =>
        ReportCatalog.ScanAsync(reportsRoot, cancellationToken);
}

public sealed class DashboardPresenter
{
    private readonly IWorkspaceRootProvider _workspaceRoots;
    private readonly string _reportsRoot;
    private readonly IDumpLibraryScanner _dumps;
    private readonly IReportCatalogScanner _reports;
    private readonly IDashboardView _view;

    public DashboardPresenter(string dumpsRoot, string reportsRoot, IDumpLibraryScanner dumps,
        IReportCatalogScanner reports, IDashboardView view)
        : this(new FixedWorkspaceRootProvider(dumpsRoot), reportsRoot, dumps, reports, view)
    {
    }

    public DashboardPresenter(IWorkspaceRootProvider workspaceRoots, string reportsRoot, IDumpLibraryScanner dumps,
        IReportCatalogScanner reports, IDashboardView view)
    {
        _workspaceRoots = workspaceRoots;
        _reportsRoot = reportsRoot;
        _dumps = dumps;
        _reports = reports;
        _view = view;
    }

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        var dumpCandidates = await _dumps.ScanAsync(_workspaceRoots.DumpsRoot, cancellationToken).ConfigureAwait(false);
        var reportSets = await _reports.ScanAsync(_reportsRoot, cancellationToken).ConfigureAwait(false);
        var latest = reportSets.OrderByDescending(item => item.GeneratedAtUtc ?? DateTimeOffset.MinValue)
            .ThenBy(item => item.DisplayName, StringComparer.Ordinal).FirstOrDefault();
        var noDumps = dumpCandidates.Count == 0;
        var validDumpCount = dumpCandidates.Count(item => item.State == DumpCandidateState.Valid);
        var duplicateCount = dumpCandidates.Count(item => item.State == DumpCandidateState.Duplicate);
        _view.Render(new(dumpCandidates.Count, validDumpCount,
            reportSets.Count, latest is null ? null : new(latest.DisplayName, latest.State, latest.GeneratedAtUtc),
            noDumps, validDumpCount >= 2,
            noDumps ? "No RTTI dumps detected. Open dumps folder to add a compatible dump."
                : validDumpCount < 2 && duplicateCount > 0
                    ? "Add a second unique valid RTTI dump; duplicate content is not counted twice."
                : validDumpCount < 2 ? "Add a second valid RTTI dump to start an Old/New comparison."
                : "Ready to compare or explore RTTI reports."));
    }

    private sealed class FixedWorkspaceRootProvider(string root) : IWorkspaceRootProvider
    {
        public string DumpsRoot { get; } = Path.GetFullPath(root);
    }
}
