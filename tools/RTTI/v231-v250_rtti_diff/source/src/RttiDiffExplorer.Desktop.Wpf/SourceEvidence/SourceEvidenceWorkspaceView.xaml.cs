using System.Windows;
using System.Windows.Controls;

namespace RttiDiffExplorer.Desktop.Wpf.SourceEvidence;

public enum SourceWorkspaceLayout { Wide, Stacked }

public partial class SourceEvidenceWorkspaceView : UserControl
{
    public SourceEvidenceWorkspaceView()
    {
        InitializeComponent();
        SizeChanged += (_, _) => ApplyLayout();
        Loaded += (_, _) => ApplyLayout();
    }

    public SourceWorkspaceLayout WorkspaceLayout { get; private set; }

    private void ApplyLayout()
    {
        var stacked = ActualWidth > 0 && ActualWidth < 1100;
        WorkspaceLayout = stacked ? SourceWorkspaceLayout.Stacked : SourceWorkspaceLayout.Wide;
        SourceGrid.ColumnDefinitions.Clear(); SourceGrid.RowDefinitions.Clear();
        if (stacked)
        {
            SourceGrid.ColumnDefinitions.Add(new ColumnDefinition());
            SourceGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            SourceGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(8) });
            SourceGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(OldHost, 0); Grid.SetColumn(OldHost, 0); Grid.SetRow(SourceSplitter, 1); Grid.SetColumn(SourceSplitter, 0); Grid.SetRow(NewHost, 2); Grid.SetColumn(NewHost, 0);
            SourceSplitter.ResizeDirection = GridResizeDirection.Rows;
        }
        else
        {
            SourceGrid.RowDefinitions.Add(new RowDefinition());
            SourceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            SourceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            SourceGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(OldHost, 0); Grid.SetColumn(OldHost, 0); Grid.SetRow(SourceSplitter, 0); Grid.SetColumn(SourceSplitter, 1); Grid.SetRow(NewHost, 0); Grid.SetColumn(NewHost, 2);
            SourceSplitter.ResizeDirection = GridResizeDirection.Columns;
        }
    }
}
