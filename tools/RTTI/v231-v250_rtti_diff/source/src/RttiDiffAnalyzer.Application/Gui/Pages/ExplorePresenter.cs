using RttiDiffAnalyzer.Context;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Navigation;
using RttiDiffAnalyzer.Reports;
using RttiDiffAnalyzer.SourceEvidence;
using System.Text.RegularExpressions;

namespace RttiDiffAnalyzer.Cli.Gui.Pages;

public sealed record ExploreQuery
{
    public string? Text { get; init; }
    public IReadOnlyCollection<ChangeSeverity>? Severities { get; init; }
    public IReadOnlyCollection<RttiEntityKind>? EntityKinds { get; init; }
    public IReadOnlyCollection<ChangeKind>? ChangeKinds { get; init; }
    public IReadOnlyCollection<ChangeConfidence>? Confidences { get; init; }
    public IReadOnlyCollection<string>? DomainIds { get; init; }
}

public sealed record ExploreListItem(
    string Id,
    string EntityPath,
    RttiEntityKind EntityKind,
    ChangeKind ChangeKind,
    ChangeSeverity Severity,
    ChangeConfidence Confidence,
    IReadOnlyList<string> Domains);

public sealed record ExploreDelta(string Field, string? Before, string? After);

public sealed record ExploreAnnotation(string DomainId, DomainConfidence Confidence, string RuleId,
    IReadOnlyList<string> Evidence);

public sealed record ExploreChangeDetail(
    string Id,
    string EntityPath,
    string RuleCode,
    string Rationale,
    IReadOnlyList<ExploreDelta> Deltas,
    IReadOnlyList<string> RelatedCandidates,
    IReadOnlyList<ExploreAnnotation> Annotations,
    string? OldSourceFragment,
    string? NewSourceFragment,
    string SourceAvailabilityMessage);

public enum ExploreViewMode { Flat, Grouped }
public enum ExploreSort { EntityPath, Severity, EntityKind, ChangeKind, Confidence }

public sealed record ExploreSummaryState(int Total, int Breaking, int ReviewRequired, int Compatible, int Informational);

public sealed record ExploreFacetItem(
    string Label,
    int Count,
    ChangeSeverity? Severity = null,
    RttiEntityKind? EntityKind = null,
    ChangeKind? ChangeKind = null,
    ChangeConfidence? Confidence = null,
    string? DomainId = null);

public sealed record ExploreFacetState(
    IReadOnlyList<ExploreFacetItem> Severities,
    IReadOnlyList<ExploreFacetItem> EntityKinds,
    IReadOnlyList<ExploreFacetItem> ChangeKinds,
    IReadOnlyList<ExploreFacetItem> Confidences,
    IReadOnlyList<ExploreFacetItem> Domains)
{
    public static ExploreFacetState Empty { get; } = new([], [], [], [], []);
}

public sealed record ExploreOwnerItem(
    string OwnerPath,
    int ChangeCount,
    ChangeSeverity HighestSeverity,
    IReadOnlyDictionary<RttiEntityKind, int> KindCounts,
    IReadOnlyDictionary<ChangeConfidence, int> ConfidenceCounts,
    IReadOnlyDictionary<string, int> DomainCounts);

public sealed record ExploreViewState(
    IReadOnlyList<ExploreListItem> Items,
    int TotalCount,
    int PageIndex,
    int PageCount,
    bool CanPreviousPage,
    bool CanNextPage,
    string? SelectedChangeId,
    ExploreChangeDetail? Selected,
    bool CanSelectPrevious,
    bool CanSelectNext,
    bool CanExportContext,
    string Message)
{
    public ExploreSummaryState Summary { get; init; } = new(0, 0, 0, 0, 0);
    public ExploreFacetState Facets { get; init; } = ExploreFacetState.Empty;
    public ExploreViewMode ViewMode { get; init; }
    public ExploreSort Sort { get; init; }
    public IReadOnlyList<ExploreOwnerItem> Owners { get; init; } = [];
    public int OwnerTotalCount { get; init; }
    public int OwnerPageIndex { get; init; }
    public int OwnerPageCount { get; init; }
    public string? SelectedOwnerPath { get; init; }
}

public static class ExploreOwnerPath
{
    public static string From(string entityPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityPath);
        if (entityPath.StartsWith("global:", StringComparison.Ordinal)) return entityPath;
        var slash = entityPath.IndexOf('/');
        return slash < 0 ? entityPath : entityPath[..slash];
    }
}

public static class ExploreSeverity
{
    public static ChangeSeverity Highest(IEnumerable<ChangeSeverity> values) =>
        values.OrderBy(Rank).First();

    public static int Rank(ChangeSeverity severity) => severity switch
    {
        ChangeSeverity.Breaking => 0,
        ChangeSeverity.ReviewRequired => 1,
        ChangeSeverity.Compatible => 2,
        _ => 3,
    };
}

public enum ExploreCopyField { ChangeId, EntityPath, RuleCode }
public enum SourceEvidenceAction { Old, New, Compare }

public sealed record ExploreSelection(
    CanonicalReport Report,
    ClassifiedChange Change,
    IReadOnlyList<ClassifiedChange> VisibleChanges);

public interface IExploreView { void Render(ExploreViewState state); }

public sealed class ExplorePresenter
{
    public const int PageSize = 100;
    private const string MissingSourceMessage =
        "Exact source lines are unavailable in canonical report 1.0; normalized RTTI field deltas are shown instead.";
    private const string EmptyMessage =
        "Select a report in Reports, or use Open report set for an external report directory.";

    private readonly IExploreView _view;
    private readonly CanonicalReportReader _reader;
    private readonly ContextPackWriter _contextWriter;
    private readonly ContextEvidenceBuilder _evidenceBuilder;
    private readonly Func<ClassifiedChange, SourceEvidenceSide, CancellationToken, Task<VerifiedSourceFragment>>? _evidenceResolver;
    private CanonicalReport? _report;
    private ExploreQuery _query = new();
    private IReadOnlyList<ClassifiedChange> _filtered = Array.Empty<ClassifiedChange>();
    private int _pageIndex;
    private string? _selectedId;
    private ExploreViewMode _viewMode;
    private ExploreSort _sort;
    private IReadOnlyList<ExploreOwnerItem> _owners = [];
    private int _ownerPageIndex;
    private string? _selectedOwnerPath;

    public ExplorePresenter(IExploreView view, CanonicalReportReader? reader = null,
        ContextPackWriter? contextWriter = null,
        ContextEvidenceBuilder? evidenceBuilder = null,
        Func<ClassifiedChange, SourceEvidenceSide, CancellationToken, Task<VerifiedSourceFragment>>? evidenceResolver = null)
    {
        _view = view;
        _reader = reader ?? new CanonicalReportReader();
        _contextWriter = contextWriter ?? new ContextPackWriter();
        _evidenceBuilder = evidenceBuilder ?? new ContextEvidenceBuilder();
        _evidenceResolver = evidenceResolver;
        Render();
    }

    public ExploreSelection? CurrentSelection
    {
        get
        {
            var change = SelectedChange();
            return _report is null || change is null ? null : new(_report, change, _filtered);
        }
    }

    public async Task OpenAsync(string reportDirectory, CancellationToken cancellationToken)
    {
        _report = await _reader.ReadAsync(reportDirectory, cancellationToken).ConfigureAwait(false);
        _query = new();
        _pageIndex = 0;
        _selectedId = null;
        RefreshFiltered();
    }

    public void SetQuery(ExploreQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        _query = query;
        RefreshFiltered();
    }

    public void SetViewMode(ExploreViewMode mode)
    {
        _viewMode = mode;
        _selectedId = null;
        _selectedOwnerPath = null;
        _pageIndex = 0;
        _ownerPageIndex = 0;
        Render();
    }

    public void SetSort(ExploreSort sort)
    {
        _sort = sort;
        SortFiltered();
        BuildOwners();
        Render();
    }

    public bool SelectOwner(string ownerPath)
    {
        var index = _owners.ToList().FindIndex(owner => string.Equals(owner.OwnerPath, ownerPath, StringComparison.Ordinal));
        if (index < 0) return false;
        _selectedOwnerPath = _owners[index].OwnerPath;
        _ownerPageIndex = index / PageSize;
        _selectedId = null;
        _pageIndex = 0;
        Render();
        return true;
    }

    public bool PreviousOwnerPage()
    {
        if (_ownerPageIndex <= 0) return false;
        _ownerPageIndex--;
        Render();
        return true;
    }

    public bool NextOwnerPage()
    {
        if ((_ownerPageIndex + 1) * PageSize >= _owners.Count) return false;
        _ownerPageIndex++;
        Render();
        return true;
    }

    public bool Select(string stableId)
    {
        var index = IndexOf(stableId);
        if (index < 0) return false;
        _selectedId = stableId;
        _pageIndex = index / PageSize;
        Render();
        return true;
    }

    public bool SelectPrevious() => MoveSelection(-1);

    public bool SelectNext() => MoveSelection(1);

    public bool PreviousPage()
    {
        if (_pageIndex <= 0) return false;
        _pageIndex--;
        Render();
        return true;
    }

    public bool NextPage()
    {
        if ((_pageIndex + 1) * PageSize >= _filtered.Count) return false;
        _pageIndex++;
        Render();
        return true;
    }

    public string? CopySelected(ExploreCopyField field)
    {
        var selected = SelectedChange();
        return selected is null ? null : field switch
        {
            ExploreCopyField.ChangeId => selected.Id,
            ExploreCopyField.EntityPath => selected.EntityPath,
            ExploreCopyField.RuleCode => selected.RuleCode,
            _ => null,
        };
    }

    public async Task WriteSelectedContextAsync(Stream destination, CancellationToken cancellationToken)
    {
        if (_report is null || _selectedId is null)
            throw new InvalidOperationException("Select a report change before exporting context.");
        var selection = _evidenceResolver is null
            ? new ContextSelection([_selectedId])
            : await _evidenceBuilder.BuildAsync(_report, [_selectedId], _evidenceResolver, cancellationToken)
                .ConfigureAwait(false);
        await _contextWriter.WriteAsync(_report, selection, destination, cancellationToken).ConfigureAwait(false);
    }

    private void RefreshFiltered()
    {
        if (_report is null)
        {
            _filtered = Array.Empty<ClassifiedChange>();
            Render();
            return;
        }

        var matches = new List<ClassifiedChange>();
        string? cursor = null;
        do
        {
            var page = _report.Search(new ReportQuery
            {
                Text = _query.Text,
                Severities = _query.Severities,
                EntityKinds = _query.EntityKinds,
                ChangeKinds = _query.ChangeKinds,
                Confidences = _query.Confidences,
                PageSize = PageSize,
                Cursor = cursor,
            });
            if (page.Error is not null) throw new InvalidOperationException(page.Error);
            matches.AddRange(page.Items.Where(MatchesDomain));
            cursor = page.NextCursor;
        } while (cursor is not null);

        _filtered = matches.AsReadOnly();
        SortFiltered();
        BuildOwners();
        var selectedIndex = _selectedId is null ? -1 : IndexOf(_selectedId);
        if (selectedIndex < 0) _selectedId = null;
        _pageIndex = selectedIndex >= 0 ? selectedIndex / PageSize : Math.Min(_pageIndex, Math.Max(0, PageCount() - 1));
        Render();
    }

    private bool MatchesDomain(ClassifiedChange change)
    {
        if (_query.DomainIds is null || _query.DomainIds.Count == 0) return true;
        return DomainClassifier.Classify(change).Any(annotation =>
            _query.DomainIds.Contains(annotation.DomainId, StringComparer.OrdinalIgnoreCase));
    }

    private bool MoveSelection(int delta)
    {
        if (_filtered.Count == 0) return false;
        var current = _selectedId is null ? (delta > 0 ? -1 : _filtered.Count) : IndexOf(_selectedId);
        var target = current + delta;
        if (target < 0 || target >= _filtered.Count) return false;
        _selectedId = _filtered[target].Id;
        _pageIndex = target / PageSize;
        Render();
        return true;
    }

    private void Render()
    {
        var pageCount = PageCount();
        var visibleChanges = _viewMode == ExploreViewMode.Grouped && _selectedOwnerPath is not null
            ? _filtered.Where(change => string.Equals(ExploreOwnerPath.From(change.EntityPath), _selectedOwnerPath, StringComparison.Ordinal)).ToArray()
            : _filtered;
        var pageItems = visibleChanges.Skip(_pageIndex * PageSize).Take(PageSize).Select(Item).ToArray();
        var selected = SelectedChange();
        var selectedIndex = selected is null ? -1 : IndexOf(selected.Id);
        var state = new ExploreViewState(pageItems, visibleChanges.Count, _pageIndex,
            visibleChanges.Count == 0 ? 0 : (visibleChanges.Count + PageSize - 1) / PageSize,
            _pageIndex > 0, _pageIndex + 1 < pageCount, _selectedId, selected is null ? null : Detail(selected),
            selectedIndex > 0, selectedIndex >= 0 && selectedIndex + 1 < _filtered.Count, selected is not null,
            _report is null ? EmptyMessage :
            _filtered.Count == 0 ? "No changes match the current filters." : $"{_filtered.Count:N0} matching change(s).")
        {
            Summary = Summary(),
            Facets = Facets(),
            ViewMode = _viewMode,
            Sort = _sort,
            Owners = _owners.Skip(_ownerPageIndex * PageSize).Take(PageSize).ToArray(),
            OwnerTotalCount = _owners.Count,
            OwnerPageIndex = _ownerPageIndex,
            OwnerPageCount = _owners.Count == 0 ? 0 : (_owners.Count + PageSize - 1) / PageSize,
            SelectedOwnerPath = _selectedOwnerPath,
        };
        _view.Render(state);
    }

    private int PageCount() => _filtered.Count == 0 ? 0 : (_filtered.Count + PageSize - 1) / PageSize;

    private int IndexOf(string stableId)
    {
        for (var index = 0; index < _filtered.Count; index++)
            if (string.Equals(_filtered[index].Id, stableId, StringComparison.Ordinal)) return index;
        return -1;
    }

    private ClassifiedChange? SelectedChange() => _selectedId is null ? null :
        _filtered.FirstOrDefault(change => string.Equals(change.Id, _selectedId, StringComparison.Ordinal));

    private static ExploreListItem Item(ClassifiedChange change) => new(change.Id, change.EntityPath,
        change.EntityKind, change.ChangeKind, change.Severity, change.Confidence,
        DomainClassifier.Classify(change).Select(annotation => annotation.DomainId).ToArray());

    private static ExploreChangeDetail Detail(ClassifiedChange change) => new(change.Id, change.EntityPath,
        change.RuleCode, change.Rationale,
        change.Deltas.Select(delta => new ExploreDelta(delta.Field, delta.OldValue, delta.NewValue)).ToArray(),
        change.RelatedCandidates,
        DomainClassifier.Classify(change).Select(annotation => new ExploreAnnotation(annotation.DomainId,
            annotation.Confidence, annotation.RuleId, annotation.Evidence)).ToArray(),
        null, null, MissingSourceMessage);

    private ExploreSummaryState Summary()
    {
        var changes = _report?.Changes ?? [];
        return new(changes.Count,
            changes.Count(item => item.Severity == ChangeSeverity.Breaking),
            changes.Count(item => item.Severity == ChangeSeverity.ReviewRequired),
            changes.Count(item => item.Severity == ChangeSeverity.Compatible),
            changes.Count(item => item.Severity == ChangeSeverity.Informational));
    }

    private ExploreFacetState Facets()
    {
        var changes = _report?.Changes ?? [];
        return new(
            Enum.GetValues<ChangeSeverity>()
                .Select(value => new ExploreFacetItem(HumanizeLabel(value.ToString()), changes.Count(item => item.Severity == value), Severity: value))
                .Where(item => item.Count > 0).OrderBy(item => item.Severity!.Value.ToString(), StringComparer.Ordinal).ToArray(),
            Enum.GetValues<RttiEntityKind>()
                .Select(value => new ExploreFacetItem(HumanizeLabel(value.ToString()), changes.Count(item => item.EntityKind == value), EntityKind: value))
                .Where(item => item.Count > 0).OrderBy(item => item.EntityKind!.Value.ToString(), StringComparer.Ordinal).ToArray(),
            Enum.GetValues<ChangeKind>()
                .Select(value => new ExploreFacetItem(HumanizeLabel(value.ToString()), changes.Count(item => item.ChangeKind == value), ChangeKind: value))
                .Where(item => item.Count > 0).OrderBy(item => item.ChangeKind!.Value.ToString(), StringComparer.Ordinal).ToArray(),
            Enum.GetValues<ChangeConfidence>()
                .Select(value => new ExploreFacetItem(HumanizeLabel(value.ToString()), changes.Count(item => item.Confidence == value), Confidence: value))
                .Where(item => item.Count > 0).OrderBy(item => item.Confidence!.Value.ToString(), StringComparer.Ordinal).ToArray(),
            new[] { "Combat", "Cyberware", "Player", "UI", "Vehicles", "Unknown" }
                .Select(domain => new ExploreFacetItem(domain,
                    changes.Count(item => DomainClassifier.Classify(item).Any(annotation => annotation.DomainId == domain)), DomainId: domain))
                .Where(item => item.Count > 0).OrderBy(item => item.DomainId, StringComparer.Ordinal).ToArray());
    }

    private static string HumanizeLabel(string value)
    {
        var spaced = Regex.Replace(value, "([a-z0-9])([A-Z])", "$1 $2").Replace('_', ' ').Replace('-', ' ').Trim();
        if (spaced.Length == 0) return string.Empty;
        var words = spaced.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return string.Join(' ', words.Select((word, index) => index == 0 || word.All(character => char.IsUpper(character) || char.IsDigit(character))
            ? word
            : word.ToLowerInvariant()));
    }

    private void SortFiltered()
    {
        IOrderedEnumerable<ClassifiedChange> ordered = _sort switch
        {
            ExploreSort.Severity => _filtered.OrderBy(item => ExploreSeverity.Rank(item.Severity)),
            ExploreSort.EntityKind => _filtered.OrderBy(item => item.EntityKind),
            ExploreSort.ChangeKind => _filtered.OrderBy(item => item.ChangeKind),
            ExploreSort.Confidence => _filtered.OrderBy(item => item.Confidence),
            _ => _filtered.OrderBy(item => item.EntityPath, StringComparer.Ordinal),
        };
        _filtered = ordered.ThenBy(item => item.EntityPath, StringComparer.Ordinal)
            .ThenBy(item => item.Id, StringComparer.Ordinal).ToArray();
    }

    private void BuildOwners()
    {
        _owners = _filtered.GroupBy(change => ExploreOwnerPath.From(change.EntityPath), StringComparer.Ordinal)
            .Select(group => new ExploreOwnerItem(
                group.Key,
                group.Count(),
                ExploreSeverity.Highest(group.Select(item => item.Severity)),
                group.GroupBy(item => item.EntityKind).ToDictionary(item => item.Key, item => item.Count()),
                group.GroupBy(item => item.Confidence).ToDictionary(item => item.Key, item => item.Count()),
                group.SelectMany(item => DomainClassifier.Classify(item)).GroupBy(item => item.DomainId, StringComparer.Ordinal)
                    .ToDictionary(item => item.Key, item => item.Count(), StringComparer.Ordinal)))
            .OrderBy(item => ExploreSeverity.Rank(item.HighestSeverity))
            .ThenBy(item => item.OwnerPath, StringComparer.Ordinal)
            .ToArray();
        if (_selectedOwnerPath is not null && _owners.All(owner => owner.OwnerPath != _selectedOwnerPath))
            _selectedOwnerPath = null;
        _ownerPageIndex = Math.Min(_ownerPageIndex, Math.Max(0, (_owners.Count - 1) / PageSize));
    }
}
