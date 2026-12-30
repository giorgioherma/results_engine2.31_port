using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;

namespace RttiDiffExplorer.Desktop.Wpf.Views;

public partial class ReportsView : UserControl
{
    public ReportsView() => InitializeComponent();

    private void OnReportDoubleClick(object sender, MouseButtonEventArgs eventArgs)
    {
        if (eventArgs.OriginalSource is not DependencyObject source ||
            ItemsControl.ContainerFromElement(ReportsList, source) is not ListViewItem ||
            DataContext is not ReportsViewModel viewModel ||
            !viewModel.ExploreSelectedCommand.CanExecute(null)) return;
        viewModel.ExploreSelectedCommand.Execute(null);
    }
}
