using RttiDiffAnalyzer.Reports;

namespace RttiDiffAnalyzer.Cli.Gui.Pages;

public sealed record ReportItemViewState(
    string DirectoryPath,
    string DisplayName,
    ReportIntegrityState Integrity,
    DateTimeOffset? GeneratedAtUtc,
    string SourceSummary,
    string? Diagnostic,
    bool CanOpenFolder,
    bool CanOpenReport);

public sealed record ReportsViewState(IReadOnlyList<ReportItemViewState> Items, string Message);

public sealed record ReportRemovalPreparation(ReportRemovalCandidate? Candidate, string? ErrorMessage);

public interface IReportsView { void Render(ReportsViewState state); }

public sealed class ReportsPresenter
{
    private readonly string _reportsRoot;
    private readonly IReportCatalogScanner _scanner;
    private readonly IShellLocationLauncher _shell;
    private readonly ManagedReportRemovalGuard _removalGuard;
    private readonly IReportRecycleBin _recycleBin;
    private readonly IReportsView _view;
    private IReadOnlyList<ReportDescriptor> _reports = Array.Empty<ReportDescriptor>();

    public ReportsPresenter(string reportsRoot, IReportCatalogScanner scanner, IShellLocationLauncher shell, IReportsView view)
        : this(reportsRoot, scanner, shell, new ManagedReportRemovalGuard(), UnavailableReportRecycleBin.Instance, view)
    {
    }

    public ReportsPresenter(
        string reportsRoot,
        IReportCatalogScanner scanner,
        IShellLocationLauncher shell,
        ManagedReportRemovalGuard removalGuard,
        IReportRecycleBin recycleBin,
        IReportsView view)
    {
        _reportsRoot = Path.GetFullPath(reportsRoot);
        _scanner = scanner;
        _shell = shell;
        _removalGuard = removalGuard;
        _recycleBin = recycleBin;
        _view = view;
        Render();
    }

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        _reports = await _scanner.ScanAsync(_reportsRoot, cancellationToken).ConfigureAwait(false);
        Render();
    }

    public ReportRemovalPreparation PrepareRemoval(string directoryPath)
    {
        var report = Find(directoryPath);
        if (report is null)
            return new(null, "The selected report is no longer present in the current Reports catalog.");

        var validation = _removalGuard.Validate(_reportsRoot, report.DirectoryPath);
        if (!validation.IsValid || validation.CanonicalDirectory is null)
            return new(null, validation.ErrorMessage ?? "The selected report cannot be removed safely.");

        return new(new(validation.CanonicalDirectory, report.DisplayName), null);
    }

    public async Task<ReportRecycleResult> RemoveAsync(
        ReportRemovalCandidate candidate,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var report = Find(candidate.DirectoryPath);
        if (report is null || !string.Equals(report.DisplayName, candidate.DisplayName, StringComparison.Ordinal))
            return Failed("The selected report changed or is no longer present in the current Reports catalog.");

        var validation = _removalGuard.Validate(_reportsRoot, report.DirectoryPath);
        if (!validation.IsValid || validation.CanonicalDirectory is null ||
            !string.Equals(validation.CanonicalDirectory, candidate.DirectoryPath, StringComparison.OrdinalIgnoreCase))
            return Failed(validation.ErrorMessage ?? "The selected report changed and cannot be removed safely.");

        var result = await _recycleBin.RecycleAsync(validation.CanonicalDirectory, cancellationToken).ConfigureAwait(false);
        if (result.Outcome == ReportRecycleOutcome.Removed)
            await RefreshAsync(cancellationToken).ConfigureAwait(false);
        return result;
    }

    public bool OpenFolder(string directoryPath)
    {
        var report = Find(directoryPath);
        if (report is null || report.State == ReportIntegrityState.Missing) return false;
        _shell.OpenFolder(report.DirectoryPath);
        return true;
    }

    public bool OpenHtml(string directoryPath)
    {
        var report = Find(directoryPath);
        if (report is null || report.State != ReportIntegrityState.Valid) return false;
        var artifact = report.Artifacts.FirstOrDefault(item => item.FileName.EndsWith(".html", StringComparison.OrdinalIgnoreCase));
        if (artifact is null) return false;
        _shell.OpenFile(Path.Combine(report.DirectoryPath, artifact.FileName));
        return true;
    }

    private ReportDescriptor? Find(string path) => _reports.FirstOrDefault(report =>
        string.Equals(report.DirectoryPath, path, StringComparison.OrdinalIgnoreCase));

    private void Render()
    {
        var items = _reports.OrderByDescending(report => report.GeneratedAtUtc ?? DateTimeOffset.MinValue)
            .ThenBy(report => report.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(report => new ReportItemViewState(
                report.DirectoryPath,
                report.DisplayName,
                report.State,
                report.GeneratedAtUtc,
                SourceSummary(report),
                report.Diagnostics.Count == 0 ? null : string.Join(" ", report.Diagnostics),
                report.State != ReportIntegrityState.Missing,
                report.State == ReportIntegrityState.Valid && report.Artifacts.Any(item => item.FileName.EndsWith(".html", StringComparison.OrdinalIgnoreCase))))
            .ToArray();
        _view.Render(new(items, items.Length == 0 ? "No report sets are available." : $"{items.Length:N0} report set(s)."));
    }

    private static ReportRecycleResult Failed(string message) => new(ReportRecycleOutcome.Failed, message);

    private sealed class UnavailableReportRecycleBin : IReportRecycleBin
    {
        public static UnavailableReportRecycleBin Instance { get; } = new();

        public Task<ReportRecycleResult> RecycleAsync(string directoryPath, CancellationToken cancellationToken) =>
            Task.FromResult(Failed("Report removal is not configured."));
    }

    private static string SourceSummary(ReportDescriptor report)
    {
        if (report.OldSource is null || report.NewSource is null) return "Source identities unavailable";
        return $"{report.OldSource.DisplayName} → {report.NewSource.DisplayName}";
    }
}
