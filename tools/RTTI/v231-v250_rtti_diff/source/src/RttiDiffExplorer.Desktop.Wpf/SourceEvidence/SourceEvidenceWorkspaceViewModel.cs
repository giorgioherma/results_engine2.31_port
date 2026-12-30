using RttiDiffAnalyzer.SourceEvidence;
using RttiDiffAnalyzer.Cli.Gui.SourceEvidence;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;

namespace RttiDiffExplorer.Desktop.Wpf.SourceEvidence;

public sealed class SourceEvidenceWorkspaceViewModel : ObservableObject, ISourceEvidenceView
{
    private readonly Action<int> _navigate;
    private readonly Action _return;
    private readonly Func<SourceEvidenceSide, CancellationToken, Task> _locate;
    private readonly Action<string> _copy;
    private bool _syncing;
    private VirtualJsonDocumentModel? _old;
    private VirtualJsonDocumentModel? _new;
    private bool _synchronized = true;
    private string _search = "";
    private string _status = "Open verified source evidence from Explore.";

    public SourceEvidenceWorkspaceViewModel(Action<int> navigateChange, Action @return,
        Func<SourceEvidenceSide, CancellationToken, Task> locate, Action<string>? copy = null)
    {
        _navigate = navigateChange; _return = @return; _locate = locate; _copy = copy ?? (_ => { });
        PreviousChangeCommand = new AsyncCommand(_ => { _navigate(-1); return Task.CompletedTask; });
        NextChangeCommand = new AsyncCommand(_ => { _navigate(1); return Task.CompletedTask; });
        ReturnCommand = new AsyncCommand(_ => { _return(); return Task.CompletedTask; });
        LocateOldCommand = new AsyncCommand(_ => _locate(SourceEvidenceSide.Old, CancellationToken.None));
        LocateNewCommand = new AsyncCommand(_ => _locate(SourceEvidenceSide.New, CancellationToken.None));
        CopyOldCommand = new AsyncCommand(_ => { Copy(OldDocument); return Task.CompletedTask; }, _ => OldDocument is not null);
        CopyNewCommand = new AsyncCommand(_ => { Copy(NewDocument); return Task.CompletedTask; }, _ => NewDocument is not null);
        PreviousMatchCommand = new AsyncCommand(_ => { Find(false); return Task.CompletedTask; });
        NextMatchCommand = new AsyncCommand(_ => { Find(true); return Task.CompletedTask; });
    }

    public VirtualJsonDocumentModel? OldDocument { get => _old; private set => SetProperty(ref _old, value); }
    public VirtualJsonDocumentModel? NewDocument { get => _new; private set => SetProperty(ref _new, value); }
    public bool SynchronizedScrolling { get => _synchronized; set => SetProperty(ref _synchronized, value); }
    public string SearchText { get => _search; set => SetProperty(ref _search, value ?? ""); }
    public string StatusMessage { get => _status; private set => SetProperty(ref _status, value); }
    public VirtualJsonViewport? OldViewport => OldDocument?.GetViewport();
    public VirtualJsonViewport? NewViewport => NewDocument?.GetViewport();
    public AsyncCommand PreviousChangeCommand { get; }
    public AsyncCommand NextChangeCommand { get; }
    public AsyncCommand ReturnCommand { get; }
    public AsyncCommand LocateOldCommand { get; }
    public AsyncCommand LocateNewCommand { get; }
    public AsyncCommand CopyOldCommand { get; }
    public AsyncCommand CopyNewCommand { get; }
    public AsyncCommand PreviousMatchCommand { get; }
    public AsyncCommand NextMatchCommand { get; }

    public void LoadVerifiedDocuments(SourceEvidenceResult? old, SourceEvidenceResult? @new) => ApplyEvidence(old, @new);
    public void Render(SourceEvidenceViewState state)
    {
        ApplyEvidence(state.Old, state.New);
        if (state.IsLoading) StatusMessage = state.Message;
    }
    public void ApplyEvidence(SourceEvidenceResult? old, SourceEvidenceResult? @new)
    {
        OldDocument = Build(old); NewDocument = Build(@new);
        var unavailable = new[] { old, @new }.FirstOrDefault(x => x is not null && x.State != SourceLocationState.Exact);
        StatusMessage = unavailable is null ? "Verified source documents ready." : $"{unavailable.Side}: {unavailable.State}. {unavailable.Diagnostic}";
        Refresh();
    }

    public void Scroll(SourceEvidenceSide side, int line)
    {
        var source = side == SourceEvidenceSide.Old ? OldDocument : NewDocument;
        var target = side == SourceEvidenceSide.Old ? NewDocument : OldDocument;
        source?.ScrollToLine(line);
        if (SynchronizedScrolling && !_syncing && source is not null && target is not null)
        { try { _syncing = true; target.ScrollToLine(source.FirstVisibleLine); } finally { _syncing = false; } }
        Refresh();
    }

    private static VirtualJsonDocumentModel? Build(SourceEvidenceResult? result) => result?.State == SourceLocationState.Exact && result.Utf8Json is not null ? new(result.Utf8Json, result.Range) : null;
    private void Find(bool forward) { if (forward) { OldDocument?.FindNext(SearchText); NewDocument?.FindNext(SearchText); } else { OldDocument?.FindPrevious(SearchText); NewDocument?.FindPrevious(SearchText); } Refresh(); }
    private void Copy(VirtualJsonDocumentModel? document) { if (document is not null) _copy(document.GetViewport().Text); }
    private void Refresh() { OnPropertyChanged(nameof(OldViewport)); OnPropertyChanged(nameof(NewViewport)); CopyOldCommand.NotifyCanExecuteChanged(); CopyNewCommand.NotifyCanExecuteChanged(); }
}
