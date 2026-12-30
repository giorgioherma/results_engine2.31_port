using System.Windows;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;

namespace RttiDiffExplorer.Desktop.Wpf.Platform;

public sealed class WpfConfirmationService(Window owner) : IConfirmationService
{
    public bool ConfirmReset(GuiSettings settings) => MessageBox.Show(
        owner,
        "Reset application preferences?" + Environment.NewLine + Environment.NewLine +
        "This clears recent sources, output and format preferences, and " +
        $"{settings.AdditionalAllowedRoots.Count} user-added folder permission(s)." + Environment.NewLine + Environment.NewLine +
        "Built-in folders remain available. No folder or file will be deleted.",
        "Reset settings",
        MessageBoxButton.YesNo,
        MessageBoxImage.Warning,
        MessageBoxResult.No) == MessageBoxResult.Yes;
}
