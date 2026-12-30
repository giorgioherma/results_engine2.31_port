using System.Windows;
using System.Windows.Controls;

namespace RttiDiffExplorer.Desktop.Wpf.Views;

public enum ExploreWorkspaceLayout { Wide, Stacked }

public partial class ExploreView : UserControl
{
    private const double StackBreakpoint = 1100;

    public ExploreView()
    {
        InitializeComponent();
        SizeChanged += (_, _) => ApplyWorkspaceLayout();
        Loaded += (_, _) => ApplyWorkspaceLayout();
    }

    public ExploreWorkspaceLayout WorkspaceLayout { get; private set; }

    private void ApplyWorkspaceLayout()
    {
        var stacked = ActualWidth > 0 && ActualWidth < StackBreakpoint;
        WorkspaceLayout = stacked ? ExploreWorkspaceLayout.Stacked : ExploreWorkspaceLayout.Wide;
        WorkspaceGrid.ColumnDefinitions.Clear();
        WorkspaceGrid.RowDefinitions.Clear();
        if (stacked)
        {
            WorkspaceScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            WorkspaceScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            WorkspaceGrid.Height = Math.Max(480, WorkspaceScroll.ActualHeight);
            WorkspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            WorkspaceGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            WorkspaceGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            WorkspaceGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(LeftWorkspaceHost, 0); Grid.SetColumn(LeftWorkspaceHost, 0);
            Grid.SetRow(InspectorSplitter, 1); Grid.SetColumn(InspectorSplitter, 0);
            Grid.SetRow(InspectorHost, 2); Grid.SetColumn(InspectorHost, 0);
            InspectorSplitter.HorizontalAlignment = HorizontalAlignment.Stretch;
            InspectorSplitter.VerticalAlignment = VerticalAlignment.Stretch;
            InspectorSplitter.ResizeDirection = GridResizeDirection.Rows;
        }
        else
        {
            WorkspaceScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            WorkspaceScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            WorkspaceGrid.Height = double.NaN;
            WorkspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5, GridUnitType.Star), MinWidth = 420 });
            WorkspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            WorkspaceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4, GridUnitType.Star), MinWidth = 380 });
            WorkspaceGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(LeftWorkspaceHost, 0); Grid.SetColumn(LeftWorkspaceHost, 0);
            Grid.SetRow(InspectorSplitter, 0); Grid.SetColumn(InspectorSplitter, 1);
            Grid.SetRow(InspectorHost, 0); Grid.SetColumn(InspectorHost, 2);
            InspectorSplitter.HorizontalAlignment = HorizontalAlignment.Stretch;
            InspectorSplitter.VerticalAlignment = VerticalAlignment.Stretch;
            InspectorSplitter.ResizeDirection = GridResizeDirection.Columns;
        }
    }
}
