using System.Windows;
using System.Windows.Controls;
using RttiDiffAnalyzer.Cli;

namespace RttiDiffExplorer.Desktop.Wpf.Views;

public partial class CompareView : UserControl
{
    private const double CompactBreakpoint = 1080;

    public CompareView()
    {
        InitializeComponent();
        FormatCombo.ItemsSource = Enum.GetValues<CliReportFormat>();
        SizeChanged += (_, _) => ApplyResponsiveLayout(ActualWidth < CompactBreakpoint);
    }

    public bool IsCompactLayout { get; private set; }

    private void ApplyResponsiveLayout(bool compact)
    {
        IsCompactLayout = compact;
        SourcesGrid.ColumnDefinitions.Clear();
        SourcesGrid.RowDefinitions.Clear();
        if (compact)
        {
            SourcesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            SourcesGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            SourcesGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(64) });
            SourcesGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(OldSourceCard, 0);
            Grid.SetColumn(OldSourceCard, 0);
            Grid.SetRow(SwapButton, 1);
            Grid.SetColumn(SwapButton, 0);
            Grid.SetRow(NewSourceCard, 2);
            Grid.SetColumn(NewSourceCard, 0);
        }
        else
        {
            SourcesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            SourcesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(72) });
            SourcesGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            SourcesGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(OldSourceCard, 0);
            Grid.SetColumn(OldSourceCard, 0);
            Grid.SetRow(SwapButton, 0);
            Grid.SetColumn(SwapButton, 1);
            Grid.SetRow(NewSourceCard, 0);
            Grid.SetColumn(NewSourceCard, 2);
        }
    }
}
