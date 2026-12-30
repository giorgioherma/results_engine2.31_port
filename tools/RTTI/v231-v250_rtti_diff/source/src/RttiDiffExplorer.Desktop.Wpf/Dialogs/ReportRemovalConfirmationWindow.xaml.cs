using System.Windows;
using System.Windows.Input;
using RttiDiffAnalyzer.Cli.Gui.Pages;

namespace RttiDiffExplorer.Desktop.Wpf.Dialogs;

public partial class ReportRemovalConfirmationWindow : Window
{
    public ReportRemovalConfirmationWindow(ReportRemovalCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        InitializeComponent();
        ReportNameText.Text = candidate.DisplayName;
        ReportPathTextBox.Text = candidate.DirectoryPath;
    }

    public bool Confirmed { get; private set; }

    public bool CanMoveFromTitleBar => true;

    public void Cancel() => CloseWith(false);

    internal void Confirm() => CloseWith(true);

    private void CancelClicked(object sender, RoutedEventArgs eventArgs) => Cancel();

    private void ConfirmClicked(object sender, RoutedEventArgs eventArgs) => Confirm();

    private void CancelExecuted(object sender, ExecutedRoutedEventArgs eventArgs) => Cancel();

    private void TitleBarMouseLeftButtonDown(object sender, MouseButtonEventArgs eventArgs)
    {
        if (eventArgs.ChangedButton != MouseButton.Left) return;
        DragMove();
    }

    private void CloseWith(bool confirmed)
    {
        Confirmed = confirmed;
        if (!IsVisible) return;
        DialogResult = confirmed;
    }
}
