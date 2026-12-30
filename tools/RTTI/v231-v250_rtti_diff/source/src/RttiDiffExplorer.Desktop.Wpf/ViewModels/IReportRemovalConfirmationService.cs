using RttiDiffAnalyzer.Cli.Gui.Pages;

namespace RttiDiffExplorer.Desktop.Wpf.ViewModels;

public interface IReportRemovalConfirmationService
{
    bool ConfirmRemoval(ReportRemovalCandidate candidate);
}
