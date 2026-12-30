using System.Windows;
using System.IO;
using Microsoft.Win32;
using RttiDiffAnalyzer.Cli.Gui;
using RttiDiffAnalyzer.Cli.Gui.SourceEvidence;
using RttiDiffAnalyzer.Context;
using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.SourceEvidence;
using RttiDiffExplorer.Desktop.Wpf.ViewModels;

namespace RttiDiffExplorer.Desktop.Wpf.Platform;

public sealed class WpfExploreInteractionService : IExploreInteractionService
{
    private readonly Window _owner;

    public WpfExploreInteractionService(Window owner, string reportsRoot)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        ReportsRoot = Path.GetFullPath(reportsRoot ?? throw new ArgumentNullException(nameof(reportsRoot)));
    }

    public string ReportsRoot { get; }

    public string? ChooseReportDirectory()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select an RTTI Diff Explorer report set",
            Multiselect = false,
            InitialDirectory = ReportsRoot,
        };
        return dialog.ShowDialog(_owner) == true ? dialog.FolderName : null;
    }

    public Task<Stream?> CreateContextExportAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var dialog = new SaveFileDialog
        {
            Title = "Export selected RTTI context",
            Filter = "JSON context pack (*.json)|*.json",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = "rtti-context.json",
        };
        Stream? stream = dialog.ShowDialog(_owner) == true
            ? new FileStream(dialog.FileName, FileMode.Create, FileAccess.Write, FileShare.None)
            : null;
        return Task.FromResult(stream);
    }

    public void CopyText(string text)
    {
        if (!string.IsNullOrEmpty(text)) Clipboard.SetText(text);
    }
}

public sealed class VerifiedChangePreviewService : IChangePreviewService
{
    private readonly IGuiSourceCandidateProvider _candidates;
    private readonly Func<GuiSettings> _settings;
    private readonly VerifiedSourceEvidenceService _evidence = new(DumpReadLimits.Default);

    public VerifiedChangePreviewService(ApplicationPaths paths, Func<GuiSettings> settings)
    {
        _candidates = new GuiSourceCandidateProvider(paths ?? throw new ArgumentNullException(nameof(paths)));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public async Task<SourcePreviewState> LoadAsync(
        RttiDiffAnalyzer.Cli.Gui.Pages.ExploreSelection selection,
        SourceEvidenceSide side,
        CancellationToken cancellationToken)
    {
        var paths = await _candidates.DiscoverAsync(_settings(), null, cancellationToken).ConfigureAwait(false);
        var expected = side == SourceEvidenceSide.Old ? selection.Report.OldSource : selection.Report.NewSource;
        var fragment = await _evidence.ResolveFragmentAsync(
            new(expected, selection.Change, side, paths, null),
            ContextPackWriter.MaximumFragmentBytes,
            cancellationToken).ConfigureAwait(false);
        var message = fragment.Content is not null
            ? fragment.Truncated ? "Exact verified source preview (bounded and truncated)." : "Exact verified source preview."
            : fragment.Limitations.FirstOrDefault() ?? "Exact source evidence is unavailable.";
        return new(side, fragment.State, fragment.LogicalPath, fragment.Content, message, fragment.Truncated);
    }
}
