using System.Windows;
using System.Windows.Input;

namespace RttiDiffExplorer.Desktop.Wpf.Dialogs;

public enum SourcePickerChoice
{
    Cancelled,
    Zip,
    Directory,
}

public partial class SourcePickerWindow : Window
{
    public SourcePickerWindow()
    {
        InitializeComponent();
        Choice = SourcePickerChoice.Cancelled;
    }

    public SourcePickerChoice Choice { get; private set; }

    public bool CanMoveFromTitleBar => true;

    public SourcePickerChoice Choose()
    {
        Choice = SourcePickerChoice.Cancelled;
        _ = ShowDialog();
        return Choice;
    }

    public void Cancel() => CloseWith(SourcePickerChoice.Cancelled);

    private void ZipClicked(object sender, RoutedEventArgs eventArgs) => CloseWith(SourcePickerChoice.Zip);

    private void DirectoryClicked(object sender, RoutedEventArgs eventArgs) => CloseWith(SourcePickerChoice.Directory);

    private void CancelClicked(object sender, RoutedEventArgs eventArgs) => Cancel();

    private void CancelExecuted(object sender, ExecutedRoutedEventArgs eventArgs) => Cancel();

    private void TitleBarMouseLeftButtonDown(object sender, MouseButtonEventArgs eventArgs)
    {
        if (eventArgs.ChangedButton != MouseButton.Left) return;
        DragMove();
    }

    private void CloseWith(SourcePickerChoice choice)
    {
        Choice = choice;
        if (!IsVisible) return;
        DialogResult = choice != SourcePickerChoice.Cancelled;
    }
}
