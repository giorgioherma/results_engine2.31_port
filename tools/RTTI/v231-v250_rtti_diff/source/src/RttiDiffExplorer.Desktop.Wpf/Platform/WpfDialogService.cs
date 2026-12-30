using System.Windows;
using Microsoft.Win32;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffExplorer.Desktop.Wpf.Dialogs;

namespace RttiDiffExplorer.Desktop.Wpf.Platform;

public sealed class WpfDialogService(Window owner) : IGuiDialogService
{
    private readonly Window _owner = owner ?? throw new ArgumentNullException(nameof(owner));

    public string? BrowseSource() => BrowseSource(string.Empty);

    public string? BrowseSource(string initialDirectory)
    {
        var choice = new SourcePickerWindow { Owner = _owner }.Choose();
        return new SourceSelectionCoordinator(
            () => BrowseZip(initialDirectory),
            () => BrowseDirectory("Select an RTTI dump directory", initialDirectory))
            .Select(choice);
    }

    public string? BrowseOutputDirectory() => BrowseDirectory("Select report output folder");

    public string? BrowseAllowedDirectory() => BrowseDirectory("Add allowed folder");

    public string? BrowseDumpsRoot(string initialDirectory) =>
        BrowseDirectory("Select managed RTTI dump library", initialDirectory);

    private bool? ShowDialog(CommonDialog dialog) => dialog.ShowDialog(_owner);

    private string? BrowseZip(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select RTTI ZIP",
            Filter = "ZIP archives (*.zip)|*.zip",
            CheckFileExists = true,
            Multiselect = false,
            InitialDirectory = initialDirectory,
        };
        return ShowDialog(dialog) == true ? dialog.FileName : null;
    }

    private string? BrowseDirectory(string title, string? initialDirectory = null)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title,
            Multiselect = false,
            InitialDirectory = initialDirectory,
        };
        return ShowDialog(dialog) == true ? dialog.FolderName : null;
    }

}
