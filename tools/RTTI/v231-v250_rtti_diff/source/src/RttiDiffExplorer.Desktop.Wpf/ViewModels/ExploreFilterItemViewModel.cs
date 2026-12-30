namespace RttiDiffExplorer.Desktop.Wpf.ViewModels;

public enum ExploreFilterFamily { Severity, EntityKind, ChangeKind, Confidence, Domain }

public sealed class ExploreFilterItemViewModel : ObservableObject
{
    private bool _isSelected;

    public ExploreFilterItemViewModel(ExploreFilterFamily family, object value, string label, int count)
    {
        Family = family;
        Value = value;
        Label = label;
        Count = count;
    }

    public ExploreFilterFamily Family { get; }
    public object Value { get; }
    public string Label { get; }
    public int Count { get; }
    public string DisplayText => $"{Label}  {Count:N0}";
    public bool IsSelected { get => _isSelected; set => SetProperty(ref _isSelected, value); }
}
