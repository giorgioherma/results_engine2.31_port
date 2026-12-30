using System.Windows;
using RttiDiffAnalyzer.Cli.Gui.Pages;
using RttiDiffExplorer.Desktop.Wpf.Dialogs;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;

namespace RttiDiffExplorer.Desktop.Wpf.Platform;

internal interface IReportRemovalDialogFactory
{
    bool Show(Window owner, ReportRemovalCandidate candidate);
}

internal sealed class ReportRemovalDialogFactory : IReportRemovalDialogFactory
{
    public bool Show(Window owner, ReportRemovalCandidate candidate)
    {
        var dialog = new ReportRemovalConfirmationWindow(candidate) { Owner = owner };
        _ = dialog.ShowDialog();
        return dialog.Confirmed;
    }
}

public sealed class WpfReportRemovalConfirmationService : IReportRemovalConfirmationService
{
    private readonly Window _owner;
    private readonly IReportRemovalDialogFactory _dialogFactory;

    public WpfReportRemovalConfirmationService(Window owner)
        : this(owner, new ReportRemovalDialogFactory())
    {
    }

    internal WpfReportRemovalConfirmationService(Window owner, IReportRemovalDialogFactory dialogFactory)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        _dialogFactory = dialogFactory ?? throw new ArgumentNullException(nameof(dialogFactory));
    }

    public bool ConfirmRemoval(ReportRemovalCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        return _dialogFactory.Show(_owner, candidate);
    }
}
