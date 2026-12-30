using System.Windows;
using System.Windows.Threading;
using System.IO;
using System.Collections.Concurrent;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.SourceEvidence;

namespace RttiDiffExplorer.Desktop.Wpf.ViewModels;

public interface IExploreInteractionService
{
    string? ChooseReportDirectory();
    Task<Stream?> CreateContextExportAsync(CancellationToken cancellationToken);
    void CopyText(string text);
}

public interface IChangePreviewService
{
    Task<SourcePreviewState> LoadAsync(
        ExploreSelection selection,
        SourceEvidenceSide side,
        CancellationToken cancellationToken);
}

public sealed class ExploreViewModel : ObservableObject, IExploreView
{
    private readonly IExploreInteractionService _interaction;
    private readonly IChangePreviewService _preview;
    private readonly ExplorePresenter _presenter = null!;
    private readonly Dispatcher? _dispatcher;
    private readonly HashSet<ChangeSeverity> _severities = [];
    private readonly HashSet<ChangeConfidence> _confidences = [];
    private readonly HashSet<RttiEntityKind> _entityKinds = [];
    private readonly HashSet<ChangeKind> _changeKinds = [];
    private readonly HashSet<string> _domains = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<ExploreListItem> _items = Array.Empty<ExploreListItem>();
    private ExploreListItem? _selectedItem;
    private string _searchText = "";
    private int _totalCount;
    private int _pageIndex;
    private int _pageCount;
    private bool _canPreviousPage;
    private bool _canNextPage;
    private string _message = "Select a report in Reports, or use Open report set for an external report directory.";
    private string? _warning;
    private bool _rendering;
    private ExploreSummaryState _summary = new(0, 0, 0, 0, 0);
    private IReadOnlyList<ExploreFilterItemViewModel> _severityFilters = [];
    private IReadOnlyList<ExploreFilterItemViewModel> _entityKindFilters = [];
    private IReadOnlyList<ExploreFilterItemViewModel> _changeKindFilters = [];
    private IReadOnlyList<ExploreFilterItemViewModel> _confidenceFilters = [];
    private IReadOnlyList<ExploreFilterItemViewModel> _domainFilters = [];
    private ExploreViewMode _viewMode;
    private ExploreSort _sort;
    private IReadOnlyList<ExploreOwnerItem> _owners = [];
    private ExploreOwnerItem? _selectedOwner;
    private int _ownerTotalCount;
    private readonly ConcurrentDictionary<(string ChangeId, SourceEvidenceSide Side), Task<SourcePreviewState>> _previewCache = [];
    private CancellationTokenSource _selectionPreviewCancellation = new();
    private string? _previewSelectionId;

    public ExploreViewModel(IExploreInteractionService interaction, IChangePreviewService preview)
    {
        _interaction = interaction ?? throw new ArgumentNullException(nameof(interaction));
        _preview = preview ?? throw new ArgumentNullException(nameof(preview));
        var applicationDispatcher = Application.Current?.Dispatcher;
        _dispatcher = applicationDispatcher?.CheckAccess() == true ? applicationDispatcher : null;
        Inspector = new();
        OpenReportCommand = new AsyncCommand(_ => OpenChosenReportAsync());
        PreviousPageCommand = new AsyncCommand(_ => { _presenter.PreviousPage(); return Task.CompletedTask; }, _ => CanPreviousPage);
        NextPageCommand = new AsyncCommand(_ => { _presenter.NextPage(); return Task.CompletedTask; }, _ => CanNextPage);
        PreviousSelectionCommand = new AsyncCommand(_ => { _presenter.SelectPrevious(); return Task.CompletedTask; }, _ => Inspector.HasSelection);
        NextSelectionCommand = new AsyncCommand(_ => { _presenter.SelectNext(); return Task.CompletedTask; }, _ => Inspector.HasSelection);
        CopyIdCommand = CopyCommand(ExploreCopyField.ChangeId);
        CopyEntityPathCommand = CopyCommand(ExploreCopyField.EntityPath);
        CopyRuleCommand = CopyCommand(ExploreCopyField.RuleCode);
        ExportContextCommand = new AsyncCommand(_ => ExportContextAsync(), _ => Inspector.HasSelection);
        OpenOldCommand = new AsyncCommand(_ => ActivateInspectorTabAsync(InspectorTab.Old, CancellationToken.None), _ => Inspector.HasSelection);
        OpenNewCommand = new AsyncCommand(_ => ActivateInspectorTabAsync(InspectorTab.New, CancellationToken.None), _ => Inspector.HasSelection);
        CompareSourcesCommand = new AsyncCommand(_ => ActivateInspectorTabAsync(InspectorTab.Compare, CancellationToken.None), _ => Inspector.HasSelection);
        ToggleSeverityCommand = new AsyncCommand(parameter => { if (parameter is ChangeSeverity value) ToggleSeverity(value); return Task.CompletedTask; });
        ToggleConfidenceCommand = new AsyncCommand(parameter => { if (parameter is ChangeConfidence value) ToggleConfidence(value); return Task.CompletedTask; });
        ToggleDomainCommand = new AsyncCommand(parameter => { if (parameter is string value) ToggleDomain(value); return Task.CompletedTask; });
        ToggleFilterCommand = new AsyncCommand(parameter =>
        {
            if (parameter is ExploreFilterItemViewModel item) ToggleFilter(item);
            return Task.CompletedTask;
        });
        _presenter = new(this);
    }

    public IReadOnlyList<ExploreListItem> Items { get => _items; private set => SetProperty(ref _items, value); }
    public ExploreListItem? SelectedItem
    {
        get => _selectedItem;
        set
        {
            if (!SetProperty(ref _selectedItem, value) || _rendering || value is null) return;
            _presenter.Select(value.Id);
        }
    }
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (!SetProperty(ref _searchText, value ?? "") || _rendering) return;
            ApplyQuery();
        }
    }
    public int TotalCount { get => _totalCount; private set => SetProperty(ref _totalCount, value); }
    public int PageIndex { get => _pageIndex; private set => SetProperty(ref _pageIndex, value); }
    public int PageCount { get => _pageCount; private set => SetProperty(ref _pageCount, value); }
    public bool CanPreviousPage { get => _canPreviousPage; private set => SetProperty(ref _canPreviousPage, value); }
    public bool CanNextPage { get => _canNextPage; private set => SetProperty(ref _canNextPage, value); }
    public string Message { get => _message; private set => SetProperty(ref _message, value); }
    public string? Warning { get => _warning; private set => SetProperty(ref _warning, value); }
    public ChangeInspectorViewModel Inspector { get; }
    public string PageText => PageCount == 0 ? "0 / 0" : $"{PageIndex + 1} / {PageCount}";
    public ExploreSummaryState Summary { get => _summary; private set => SetProperty(ref _summary, value); }
    public IReadOnlyList<ExploreFilterItemViewModel> SeverityFilters { get => _severityFilters; private set => SetProperty(ref _severityFilters, value); }
    public IReadOnlyList<ExploreFilterItemViewModel> EntityKindFilters { get => _entityKindFilters; private set => SetProperty(ref _entityKindFilters, value); }
    public IReadOnlyList<ExploreFilterItemViewModel> ChangeKindFilters { get => _changeKindFilters; private set => SetProperty(ref _changeKindFilters, value); }
    public IReadOnlyList<ExploreFilterItemViewModel> ConfidenceFilters { get => _confidenceFilters; private set => SetProperty(ref _confidenceFilters, value); }
    public IReadOnlyList<ExploreFilterItemViewModel> DomainFilters { get => _domainFilters; private set => SetProperty(ref _domainFilters, value); }
    public IReadOnlyList<ExploreViewMode> ViewModes { get; } = Enum.GetValues<ExploreViewMode>();
    public IReadOnlyList<ExploreSort> SortOptions { get; } = Enum.GetValues<ExploreSort>();
    public ExploreViewMode ViewMode
    {
        get => _viewMode;
        set
        {
            if (!SetProperty(ref _viewMode, value) || _rendering) return;
            _presenter.SetViewMode(value);
        }
    }
    public ExploreSort Sort
    {
        get => _sort;
        set
        {
            if (!SetProperty(ref _sort, value) || _rendering) return;
            _presenter.SetSort(value);
        }
    }
    public IReadOnlyList<ExploreOwnerItem> Owners { get => _owners; private set => SetProperty(ref _owners, value); }
    public int OwnerTotalCount { get => _ownerTotalCount; private set => SetProperty(ref _ownerTotalCount, value); }
    public ExploreOwnerItem? SelectedOwner
    {
        get => _selectedOwner;
        set
        {
            if (!SetProperty(ref _selectedOwner, value) || _rendering || value is null) return;
            _presenter.SelectOwner(value.OwnerPath);
        }
    }

    public AsyncCommand OpenReportCommand { get; }
    public AsyncCommand PreviousPageCommand { get; }
    public AsyncCommand NextPageCommand { get; }
    public AsyncCommand PreviousSelectionCommand { get; }
    public AsyncCommand NextSelectionCommand { get; }
    public AsyncCommand CopyIdCommand { get; }
    public AsyncCommand CopyEntityPathCommand { get; }
    public AsyncCommand CopyRuleCommand { get; }
    public AsyncCommand ExportContextCommand { get; }
    public AsyncCommand OpenOldCommand { get; }
    public AsyncCommand OpenNewCommand { get; }
    public AsyncCommand CompareSourcesCommand { get; }
    public AsyncCommand ToggleSeverityCommand { get; }
    public AsyncCommand ToggleConfidenceCommand { get; }
    public AsyncCommand ToggleDomainCommand { get; }
    public AsyncCommand ToggleFilterCommand { get; }

    public async Task<bool> OpenAsync(string reportDirectory, CancellationToken cancellationToken)
    {
        Warning = null;
        try
        {
            await _presenter.OpenAsync(reportDirectory, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Warning = $"Unable to open report: {exception.Message}";
            return false;
        }
    }

    public void ToggleSeverity(ChangeSeverity severity) { Toggle(_severities, severity); ApplyQuery(); }
    public void ToggleConfidence(ChangeConfidence confidence) { Toggle(_confidences, confidence); ApplyQuery(); }
    public void ToggleDomain(string domain)
    {
        if (string.IsNullOrWhiteSpace(domain)) return;
        Toggle(_domains, domain.Trim());
        ApplyQuery();
    }

    public void Render(ExploreViewState state) => RunOnUi(() =>
    {
        _rendering = true;
        try
        {
            Items = state.Items;
            TotalCount = state.TotalCount;
            PageIndex = state.PageIndex;
            PageCount = state.PageCount;
            CanPreviousPage = state.CanPreviousPage;
            CanNextPage = state.CanNextPage;
            SelectedItem = state.SelectedChangeId is null ? null : Items.FirstOrDefault(item => item.Id == state.SelectedChangeId);
            PrepareInspectorSelection(state.Selected);
            Summary = state.Summary;
            UpdateFacets(state.Facets);
            ViewMode = state.ViewMode;
            Sort = state.Sort;
            Owners = state.Owners;
            OwnerTotalCount = state.OwnerTotalCount;
            SelectedOwner = state.SelectedOwnerPath is null ? null :
                Owners.FirstOrDefault(owner => owner.OwnerPath == state.SelectedOwnerPath);
            Message = state.Message;
            OnPropertyChanged(nameof(PageText));
        }
        finally { _rendering = false; }
        NotifyCommands();
    });

    private AsyncCommand CopyCommand(ExploreCopyField field) => new(_ =>
    {
        var text = _presenter.CopySelected(field);
        if (text is not null) _interaction.CopyText(text);
        return Task.CompletedTask;
    }, _ => Inspector.HasSelection);

    private async Task OpenChosenReportAsync()
    {
        var directory = _interaction.ChooseReportDirectory();
        if (directory is not null) await OpenAsync(directory, CancellationToken.None);
    }

    private async Task ExportContextAsync()
    {
        var destination = await _interaction.CreateContextExportAsync(CancellationToken.None);
        if (destination is null) return;
        await using (destination)
            await _presenter.WriteSelectedContextAsync(destination, CancellationToken.None).ConfigureAwait(false);
        Inspector.ActiveTab = InspectorTab.Context;
    }

    public async Task ActivateInspectorTabAsync(InspectorTab tab, CancellationToken cancellationToken)
    {
        Inspector.ActiveTab = tab;
        var selection = _presenter.CurrentSelection;
        if (selection is null) return;
        if (tab is InspectorTab.Summary or InspectorTab.Context) return;

        var selectedId = selection.Change.Id;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, _selectionPreviewCancellation.Token);
        Warning = null;
        try
        {
            var sides = tab == InspectorTab.Compare
                ? new[] { SourceEvidenceSide.Old, SourceEvidenceSide.New }
                : new[] { tab == InspectorTab.Old ? SourceEvidenceSide.Old : SourceEvidenceSide.New };
            var previews = await Task.WhenAll(sides.Select(side =>
                LoadPreviewCachedAsync(selection, side, linked.Token))).ConfigureAwait(false);

            if (!string.Equals(_presenter.CurrentSelection?.Change.Id, selectedId, StringComparison.Ordinal)) return;
            RunOnUi(() =>
            {
                foreach (var preview in previews) Inspector.SetPreview(preview);
                Inspector.ActiveTab = tab;
            });
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested) { }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            RunOnUi(() => Warning = $"Unable to load verified source: {exception.Message}");
        }
    }

    private async Task<SourcePreviewState> LoadPreviewCachedAsync(
        ExploreSelection selection,
        SourceEvidenceSide side,
        CancellationToken cancellationToken)
    {
        var key = (selection.Change.Id, side);
        var load = _previewCache.GetOrAdd(key, _ =>
            _preview.LoadAsync(selection, side, _selectionPreviewCancellation.Token));
        try
        {
            return await load.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch when (load.IsCanceled || load.IsFaulted)
        {
            _previewCache.TryRemove(key, out _);
            throw;
        }
    }

    private void PrepareInspectorSelection(ExploreChangeDetail? detail)
    {
        if (!string.Equals(_previewSelectionId, detail?.Id, StringComparison.Ordinal))
        {
            _selectionPreviewCancellation.Cancel();
            _selectionPreviewCancellation.Dispose();
            _selectionPreviewCancellation = new CancellationTokenSource();
            _previewSelectionId = detail?.Id;
        }

        Inspector.SetDetail(detail);
        if (detail is null) return;
        if (_previewCache.TryGetValue((detail.Id, SourceEvidenceSide.Old), out var oldPreview) && oldPreview.IsCompletedSuccessfully)
            Inspector.SetPreview(oldPreview.Result);
        if (_previewCache.TryGetValue((detail.Id, SourceEvidenceSide.New), out var newPreview) && newPreview.IsCompletedSuccessfully)
            Inspector.SetPreview(newPreview.Result);
    }

    private void ApplyQuery() => _presenter.SetQuery(new ExploreQuery
    {
        Text = SearchText,
        Severities = _severities.ToArray(),
        EntityKinds = _entityKinds.ToArray(),
        ChangeKinds = _changeKinds.ToArray(),
        Confidences = _confidences.ToArray(),
        DomainIds = _domains.ToArray(),
    });

    private void ToggleFilter(ExploreFilterItemViewModel item)
    {
        switch (item.Family)
        {
            case ExploreFilterFamily.Severity: Toggle(_severities, (ChangeSeverity)item.Value); break;
            case ExploreFilterFamily.EntityKind: Toggle(_entityKinds, (RttiEntityKind)item.Value); break;
            case ExploreFilterFamily.ChangeKind: Toggle(_changeKinds, (ChangeKind)item.Value); break;
            case ExploreFilterFamily.Confidence: Toggle(_confidences, (ChangeConfidence)item.Value); break;
            case ExploreFilterFamily.Domain: Toggle(_domains, (string)item.Value); break;
        }
        item.IsSelected = !item.IsSelected;
        ApplyQuery();
    }

    private void UpdateFacets(ExploreFacetState facets)
    {
        SeverityFilters = Facets(facets.Severities, ExploreFilterFamily.Severity, item => item.Severity!.Value, value => _severities.Contains((ChangeSeverity)value));
        EntityKindFilters = Facets(facets.EntityKinds, ExploreFilterFamily.EntityKind, item => item.EntityKind!.Value, value => _entityKinds.Contains((RttiEntityKind)value));
        ChangeKindFilters = Facets(facets.ChangeKinds, ExploreFilterFamily.ChangeKind, item => item.ChangeKind!.Value, value => _changeKinds.Contains((ChangeKind)value));
        ConfidenceFilters = Facets(facets.Confidences, ExploreFilterFamily.Confidence, item => item.Confidence!.Value, value => _confidences.Contains((ChangeConfidence)value));
        DomainFilters = Facets(facets.Domains, ExploreFilterFamily.Domain, item => item.DomainId!, value => _domains.Contains((string)value));
    }

    private static IReadOnlyList<ExploreFilterItemViewModel> Facets(
        IReadOnlyList<ExploreFacetItem> source,
        ExploreFilterFamily family,
        Func<ExploreFacetItem, object> value,
        Func<object, bool> isSelected) => source.Select(item =>
    {
        var raw = value(item);
        return new ExploreFilterItemViewModel(family, raw, item.Label, item.Count) { IsSelected = isSelected(raw) };
    }).ToArray();

    private static void Toggle<T>(HashSet<T> values, T value)
    {
        if (!values.Remove(value)) values.Add(value);
    }

    private void NotifyCommands()
    {
        PreviousPageCommand.NotifyCanExecuteChanged();
        NextPageCommand.NotifyCanExecuteChanged();
        PreviousSelectionCommand.NotifyCanExecuteChanged();
        NextSelectionCommand.NotifyCanExecuteChanged();
        CopyIdCommand.NotifyCanExecuteChanged();
        CopyEntityPathCommand.NotifyCanExecuteChanged();
        CopyRuleCommand.NotifyCanExecuteChanged();
        ExportContextCommand.NotifyCanExecuteChanged();
        OpenOldCommand.NotifyCanExecuteChanged();
        OpenNewCommand.NotifyCanExecuteChanged();
        CompareSourcesCommand.NotifyCanExecuteChanged();
    }

    private void RunOnUi(Action action)
    {
        if (_dispatcher is null || _dispatcher.CheckAccess()) action();
        else _dispatcher.Invoke(action);
    }
}
