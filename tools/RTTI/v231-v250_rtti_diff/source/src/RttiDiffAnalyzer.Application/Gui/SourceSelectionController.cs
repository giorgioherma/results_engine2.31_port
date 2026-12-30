namespace RttiDiffAnalyzer.Cli.Gui;

public sealed class SourceSelectionController : IDisposable
{
    private static readonly object SwapGate = new();
    private readonly object _gate = new();
    private readonly ISourceValidationService _validation;
    private CancellationTokenSource? _selectionCancellation;
    private SourceCardState _state = SourceCardState.NotChecked(0);
    private long _generation;
    private bool _disposed;

    public SourceSelectionController(ISourceValidationService validation)
    {
        _validation = validation ?? throw new ArgumentNullException(nameof(validation));
    }

    public event EventHandler<SourceCardState>? StateChanged;

    public SourceCardState State
    {
        get
        {
            lock (_gate) return _state;
        }
    }

    public async Task SelectAsync(string path, string? declaredLabel, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        CancellationTokenSource selectionCancellation;
        SourceCardState checking;
        long generation;
        lock (_gate)
        {
            ThrowIfDisposed();
            CancelSelectionLocked();
            generation = ++_generation;
            selectionCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _selectionCancellation = selectionCancellation;
            checking = SourceCardState.Checking(generation, fullPath, NormalizeLabel(declaredLabel));
            _state = checking;
        }
        Publish(checking);

        SourceValidationResult result;
        try
        {
            result = await _validation.ValidateAsync(
                fullPath, checking.DeclaredLabel, selectionCancellation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (selectionCancellation.IsCancellationRequested)
        {
            return;
        }

        SourceCardState? completed = null;
        lock (_gate)
        {
            if (_disposed || generation != _generation || !ReferenceEquals(selectionCancellation, _selectionCancellation)) return;
            _selectionCancellation.Dispose();
            _selectionCancellation = null;
            completed = result.IsValid
                ? SourceCardState.Valid(generation, fullPath, checking.DeclaredLabel, result)
                : SourceCardState.Invalid(generation, fullPath, checking.DeclaredLabel,
                    result.Diagnostic ?? "Source validation failed.");
            _state = completed;
        }
        Publish(completed);
    }

    public void Clear() => Cancel();

    public void Cancel()
    {
        SourceCardState cleared;
        lock (_gate)
        {
            ThrowIfDisposed();
            CancelSelectionLocked();
            cleared = SourceCardState.NotChecked(++_generation);
            _state = cleared;
        }
        Publish(cleared);
    }

    public void Swap(SourceSelectionController other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (ReferenceEquals(this, other)) return;
        SourceCardState thisState;
        SourceCardState otherState;
        lock (SwapGate)
        {
            lock (_gate)
            {
                lock (other._gate)
                {
                    ThrowIfDisposed();
                    other.ThrowIfDisposed();
                    CancelSelectionLocked();
                    other.CancelSelectionLocked();
                    thisState = other._state with { Generation = ++_generation };
                    otherState = _state with { Generation = ++other._generation };
                    _state = thisState;
                    other._state = otherState;
                }
            }
        }
        Publish(thisState);
        other.Publish(otherState);
    }

    public static bool RepresentsSameSource(SourceCardState first, SourceCardState second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var firstHash = first.Identity?.ContentHash;
        var secondHash = second.Identity?.ContentHash;
        if (!string.IsNullOrWhiteSpace(firstHash) && !string.IsNullOrWhiteSpace(secondHash))
        {
            return string.Equals(firstHash, secondHash, StringComparison.OrdinalIgnoreCase);
        }
        if (string.IsNullOrWhiteSpace(first.Path) || string.IsNullOrWhiteSpace(second.Path)) return false;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(Path.GetFullPath(first.Path), Path.GetFullPath(second.Path), comparison);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _generation++;
            CancelSelectionLocked();
        }
    }

    private void CancelSelectionLocked()
    {
        _selectionCancellation?.Cancel();
        _selectionCancellation?.Dispose();
        _selectionCancellation = null;
    }

    private void Publish(SourceCardState state)
    {
        lock (_gate)
        {
            if (_disposed) return;
        }
        StateChanged?.Invoke(this, state);
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private static string? NormalizeLabel(string? label) =>
        string.IsNullOrWhiteSpace(label) ? null : label.Trim();
}
