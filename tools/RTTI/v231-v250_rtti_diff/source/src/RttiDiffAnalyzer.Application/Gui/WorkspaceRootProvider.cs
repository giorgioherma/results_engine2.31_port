namespace RttiDiffAnalyzer.Cli.Gui;

public interface IWorkspaceRootProvider
{
    string DumpsRoot { get; }
}

public sealed class WorkspaceRootProvider : IWorkspaceRootProvider
{
    private readonly ApplicationPaths _paths;

    public WorkspaceRootProvider(ApplicationPaths paths, GuiSettings? settings = null)
    {
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
        Update(settings ?? GuiSettings.Default);
    }

    public string DumpsRoot { get; private set; } = string.Empty;

    public void Update(GuiSettings settings) =>
        DumpsRoot = WorkspacePathResolver.GetDumpsRoot(_paths, settings);
}
