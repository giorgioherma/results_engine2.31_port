using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.SourceEvidence;

namespace RttiDiffAnalyzer.Cli.Gui.SourceEvidence;

public enum SourceEvidenceMode
{
    Old,
    New,
    Compare,
}

public sealed record SourceEvidenceViewState(
    long Generation,
    SourceEvidenceMode Mode,
    ExploreSelection Selection,
    SourceEvidenceResult? Old,
    SourceEvidenceResult? New,
    bool IsLoading,
    string Message)
{
    public bool CanLocateOld => Old?.State is SourceLocationState.SourceUnavailable or SourceLocationState.SourceChanged;
    public bool CanLocateNew => New?.State is SourceLocationState.SourceUnavailable or SourceLocationState.SourceChanged;
}

public interface ISourceEvidenceView
{
    void Render(SourceEvidenceViewState state);
}

public interface ISourceEvidenceResolver
{
    Task<SourceEvidenceResult> ResolveAsync(SourceEvidenceRequest request, CancellationToken cancellationToken);
}

public sealed class VerifiedSourceEvidenceResolver : ISourceEvidenceResolver
{
    private readonly VerifiedSourceEvidenceService _service;

    public VerifiedSourceEvidenceResolver(VerifiedSourceEvidenceService service) => _service = service;

    public Task<SourceEvidenceResult> ResolveAsync(SourceEvidenceRequest request, CancellationToken cancellationToken) =>
        _service.ResolveAsync(request, cancellationToken);
}

public sealed class SourceEvidencePresenter : IDisposable
{
    private readonly IGuiSourceCandidateProvider _candidates;
    private readonly ISourceEvidenceResolver _resolver;
    private readonly ISourceEvidenceView _view;
    private readonly Func<GuiSettings> _settingsProvider;
    private CancellationTokenSource? _activeLoad;
    private long _generation;
    private bool _disposed;

    public SourceEvidencePresenter(
        IGuiSourceCandidateProvider candidates,
        ISourceEvidenceResolver resolver,
        ISourceEvidenceView view,
        GuiSettings? settings = null,
        Func<GuiSettings>? settingsProvider = null)
    {
        _candidates = candidates;
        _resolver = resolver;
        _view = view;
        _settingsProvider = settingsProvider ?? (() => settings ?? GuiSettings.Default);
    }

    public async Task LoadAsync(
        ExploreSelection selection,
        SourceEvidenceMode mode,
        string? explicitPath,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(selection);
        ObjectDisposedException.ThrowIf(_disposed, this);
        var generation = Interlocked.Increment(ref _generation);
        var previous = Interlocked.Exchange(ref _activeLoad,
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken));
        previous?.Cancel();
        previous?.Dispose();
        var token = _activeLoad.Token;

        _view.Render(new(generation, mode, selection, null, null, true, "Locating verified RTTI source..."));
        try
        {
            var paths = await _candidates.DiscoverAsync(_settingsProvider().Normalize(), explicitPath, token).ConfigureAwait(false);
            SourceEvidenceResult? old = null;
            SourceEvidenceResult? @new = null;
            if (mode is SourceEvidenceMode.Old or SourceEvidenceMode.Compare)
                old = await ResolveAsync(selection, SourceEvidenceSide.Old, paths, explicitPath, token).ConfigureAwait(false);
            if (mode is SourceEvidenceMode.New or SourceEvidenceMode.Compare)
                @new = await ResolveAsync(selection, SourceEvidenceSide.New, paths, explicitPath, token).ConfigureAwait(false);

            if (generation != Volatile.Read(ref _generation) || token.IsCancellationRequested) return;
            _view.Render(new(generation, mode, selection, old, @new, false, Message(old, @new)));
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // A newer selection owns rendering now.
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _activeLoad?.Cancel();
        _activeLoad?.Dispose();
    }

    private Task<SourceEvidenceResult> ResolveAsync(
        ExploreSelection selection,
        SourceEvidenceSide side,
        IReadOnlyList<string> paths,
        string? explicitPath,
        CancellationToken cancellationToken)
    {
        var expected = side == SourceEvidenceSide.Old ? selection.Report.OldSource : selection.Report.NewSource;
        return _resolver.ResolveAsync(new(expected, selection.Change, side, paths, explicitPath), cancellationToken);
    }

    private static string Message(SourceEvidenceResult? old, SourceEvidenceResult? @new)
    {
        var states = new[] { old, @new }.Where(result => result is not null).Select(result => result!.State).ToArray();
        return states.All(state => state == SourceLocationState.Exact)
            ? "Verified source location ready."
            : "Normalized deltas remain available. Locate the matching dump to inspect exact source.";
    }
}
