using RttiDiffAnalyzer.Discovery;

namespace RttiDiffAnalyzer.Cli.Gui.SourceEvidence;

public interface IGuiSourceCandidateProvider
{
    Task<IReadOnlyList<string>> DiscoverAsync(
        GuiSettings settings,
        string? explicitPath,
        CancellationToken cancellationToken);
}

public sealed class GuiSourceCandidateProvider : IGuiSourceCandidateProvider
{
    private readonly ApplicationPaths _paths;
    private readonly Func<string, CancellationToken, Task<IReadOnlyList<DumpCandidate>>> _scan;

    public GuiSourceCandidateProvider(
        ApplicationPaths paths,
        Func<string, CancellationToken, Task<IReadOnlyList<DumpCandidate>>>? scan = null)
    {
        _paths = paths;
        _scan = scan ?? DumpLibrary.ScanAsync;
    }

    public async Task<IReadOnlyList<string>> DiscoverAsync(
        GuiSettings settings,
        string? explicitPath,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var discovered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in Roots(settings))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!Directory.Exists(root)) continue;
            IReadOnlyList<DumpCandidate> candidates;
            try
            {
                candidates = await _scan(root, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var candidate in candidates.Where(item => item.State == DumpCandidateState.Valid))
                discovered.Add(Path.GetFullPath(candidate.Path));
        }

        if (!string.IsNullOrWhiteSpace(explicitPath))
            discovered.Add(Path.GetFullPath(explicitPath));

        return discovered.OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private IEnumerable<string> Roots(GuiSettings settings)
    {
        yield return WorkspacePathResolver.GetDumpsRoot(_paths, settings);
        foreach (var root in settings.Normalize().AdditionalAllowedRoots)
            yield return root;
    }
}
