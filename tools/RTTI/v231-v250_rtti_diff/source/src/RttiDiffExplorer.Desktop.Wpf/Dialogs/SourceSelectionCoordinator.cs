namespace RttiDiffExplorer.Desktop.Wpf.Dialogs;

public sealed class SourceSelectionCoordinator(
    Func<string?> browseZip,
    Func<string?> browseDirectory)
{
    private readonly Func<string?> _browseZip = browseZip ?? throw new ArgumentNullException(nameof(browseZip));
    private readonly Func<string?> _browseDirectory = browseDirectory ?? throw new ArgumentNullException(nameof(browseDirectory));

    public string? Select(SourcePickerChoice choice) => choice switch
    {
        SourcePickerChoice.Zip => _browseZip(),
        SourcePickerChoice.Directory => _browseDirectory(),
        _ => null,
    };
}
