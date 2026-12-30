using System.Windows.Controls;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;

namespace RttiDiffExplorer.Desktop.Wpf.Controls;

public partial class ChangeInspectorView : UserControl
{
    public ChangeInspectorView() => InitializeComponent();

    private async void OnInspectorTabSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, InspectorTabs) ||
            DataContext is not ExploreViewModel viewModel ||
            !Enum.IsDefined(typeof(InspectorTab), InspectorTabs.SelectedIndex)) return;

        await viewModel.ActivateInspectorTabAsync(
            (InspectorTab)InspectorTabs.SelectedIndex,
            CancellationToken.None);
    }
}
