using System.Windows;
using Microsoft.Win32;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;

namespace RttiDiffExplorer.Desktop.Wpf.Platform;

public sealed class WpfAiConnectionInteractionService(Window owner) : IAiConnectionInteractionService
{
    public string? ChooseProjectDirectory()
    {
        var dialog = new OpenFolderDialog { Title = "Select the Codex project root", Multiselect = false };
        return dialog.ShowDialog(owner) == true ? dialog.FolderName : null;
    }

    public void CopyText(string text) { if (!string.IsNullOrEmpty(text)) Clipboard.SetText(text); }
}
