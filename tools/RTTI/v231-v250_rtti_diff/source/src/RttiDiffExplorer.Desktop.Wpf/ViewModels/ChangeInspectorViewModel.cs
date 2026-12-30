using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.SourceEvidence;

namespace RttiDiffExplorer.Desktop.Wpf.ViewModels;

public enum InspectorTab { Summary, Old, New, Compare, Context }

public sealed record SourcePreviewState(
    SourceEvidenceSide Side,
    SourceLocationState State,
    string? LogicalPath,
    string? Content,
    string Message,
    bool IsTruncated)
{
    public bool IsExact => State == SourceLocationState.Exact && Content is not null;

    public static SourcePreviewState Empty(SourceEvidenceSide side) => new(
        side,
        SourceLocationState.SourceUnavailable,
        null,
        null,
        "Open this tab to load bounded verified source evidence.",
        false);
}

public sealed record ContextPreviewState(
    int ChangeCount,
    int DeltaCount,
    int AnnotationCount,
    string OldAvailability,
    string NewAvailability,
    string Message)
{
    public static ContextPreviewState Empty { get; } = new(
        0, 0, 0, "Not selected", "Not selected",
        "Select a change to preview its bounded context pack.");
}

public sealed class ChangeInspectorViewModel : ObservableObject
{
    private string? _id;
    private string? _entityPath;
    private string? _ruleCode;
    private string? _rationale;
    private IReadOnlyList<ExploreDelta> _deltas = Array.Empty<ExploreDelta>();
    private IReadOnlyList<ExploreAnnotation> _annotations = Array.Empty<ExploreAnnotation>();
    private SourcePreviewState _oldPreview = SourcePreviewState.Empty(SourceEvidenceSide.Old);
    private SourcePreviewState _newPreview = SourcePreviewState.Empty(SourceEvidenceSide.New);
    private ContextPreviewState _contextPreview = ContextPreviewState.Empty;
    private InspectorTab _activeTab;

    public string? Id { get => _id; private set => SetProperty(ref _id, value); }
    public string? EntityPath { get => _entityPath; private set => SetProperty(ref _entityPath, value); }
    public string? RuleCode { get => _ruleCode; private set => SetProperty(ref _ruleCode, value); }
    public string? Rationale { get => _rationale; private set => SetProperty(ref _rationale, value); }
    public IReadOnlyList<ExploreDelta> Deltas { get => _deltas; private set => SetProperty(ref _deltas, value); }
    public IReadOnlyList<ExploreAnnotation> Annotations { get => _annotations; private set => SetProperty(ref _annotations, value); }
    public SourcePreviewState OldPreview { get => _oldPreview; private set => SetProperty(ref _oldPreview, value); }
    public SourcePreviewState NewPreview { get => _newPreview; private set => SetProperty(ref _newPreview, value); }
    public ContextPreviewState ContextPreview { get => _contextPreview; private set => SetProperty(ref _contextPreview, value); }
    public InspectorTab ActiveTab
    {
        get => _activeTab;
        set
        {
            if (SetProperty(ref _activeTab, value)) OnPropertyChanged(nameof(ActiveTabIndex));
        }
    }
    public int ActiveTabIndex
    {
        get => (int)ActiveTab;
        set
        {
            if (Enum.IsDefined(typeof(InspectorTab), value)) ActiveTab = (InspectorTab)value;
        }
    }
    public bool HasSelection => Id is not null;

    public void SetDetail(ExploreChangeDetail? detail)
    {
        var selectionChanged = !string.Equals(Id, detail?.Id, StringComparison.Ordinal);
        Id = detail?.Id;
        EntityPath = detail?.EntityPath;
        RuleCode = detail?.RuleCode;
        Rationale = detail?.Rationale;
        Deltas = detail?.Deltas ?? Array.Empty<ExploreDelta>();
        Annotations = detail?.Annotations ?? Array.Empty<ExploreAnnotation>();
        if (selectionChanged)
        {
            OldPreview = SourcePreviewState.Empty(SourceEvidenceSide.Old);
            NewPreview = SourcePreviewState.Empty(SourceEvidenceSide.New);
            ActiveTab = InspectorTab.Summary;
        }
        UpdateContextPreview();
        OnPropertyChanged(nameof(HasSelection));
    }

    public void SetPreview(SourcePreviewState preview)
    {
        if (preview.Side == SourceEvidenceSide.Old) OldPreview = preview;
        else NewPreview = preview;
        UpdateContextPreview();
    }

    private void UpdateContextPreview()
    {
        ContextPreview = Id is null
            ? ContextPreviewState.Empty
            : new ContextPreviewState(
                1,
                Deltas.Count,
                Annotations.Count,
                Availability(OldPreview),
                Availability(NewPreview),
                "A bounded JSON context pack will contain only this selected change, its deltas, annotations, and verified source availability.");
    }

    private static string Availability(SourcePreviewState preview) => preview.State switch
    {
        SourceLocationState.SourceUnavailable when preview.Message.StartsWith("Open this tab", StringComparison.Ordinal) => "Not loaded",
        SourceLocationState.Exact => preview.IsTruncated ? "Exact (bounded preview)" : "Exact",
        SourceLocationState.SourceUnavailable => "Unavailable",
        _ => preview.State.ToString(),
    };
}
