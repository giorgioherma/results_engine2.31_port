using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RttiDiffAnalyzer.Cli.Gui;

namespace RttiDiffExplorer.Desktop.Wpf.Controls;

public partial class SourceCardView : UserControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(SourceCardView), new PropertyMetadata("RTTI source"));

    public static readonly DependencyProperty StateProperty = DependencyProperty.Register(
        nameof(State), typeof(SourceCardViewState), typeof(SourceCardView), new PropertyMetadata(null));

    public static readonly DependencyProperty BrowseCommandProperty = DependencyProperty.Register(
        nameof(BrowseCommand), typeof(ICommand), typeof(SourceCardView), new PropertyMetadata(null));

    public static readonly DependencyProperty ClearCommandProperty = DependencyProperty.Register(
        nameof(ClearCommand), typeof(ICommand), typeof(SourceCardView), new PropertyMetadata(null));

    public SourceCardView() => InitializeComponent();

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public SourceCardViewState? State
    {
        get => (SourceCardViewState?)GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    public ICommand? BrowseCommand
    {
        get => (ICommand?)GetValue(BrowseCommandProperty);
        set => SetValue(BrowseCommandProperty, value);
    }

    public ICommand? ClearCommand
    {
        get => (ICommand?)GetValue(ClearCommandProperty);
        set => SetValue(ClearCommandProperty, value);
    }
}
