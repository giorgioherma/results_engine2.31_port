using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reports;
using RttiDiffAnalyzer.SourceEvidence;

namespace RttiDiffAnalyzer.Context;

public sealed class ContextEvidenceBuilder
{
    public async Task<ContextSelection> BuildAsync(
        CanonicalReport report,
        IReadOnlyList<string> changeIds,
        Func<ClassifiedChange, SourceEvidenceSide, CancellationToken, Task<VerifiedSourceFragment>> resolver,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(changeIds);
        ArgumentNullException.ThrowIfNull(resolver);
        if (changeIds.Count is < 1 or > ContextPackWriter.MaximumChanges)
            throw new ArgumentOutOfRangeException(nameof(changeIds));

        var requested = changeIds.ToHashSet(StringComparer.Ordinal);
        if (requested.Count != changeIds.Count || changeIds.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Change IDs must be non-empty and unique.", nameof(changeIds));
        var missing = requested.Except(report.Changes.Select(change => change.Id), StringComparer.Ordinal).FirstOrDefault();
        if (missing is not null) throw new KeyNotFoundException($"Change '{missing}' was not found in the report.");

        var fragments = new Dictionary<string, ContextSourceFragments>(StringComparer.Ordinal);
        foreach (var change in report.Changes.Where(change => requested.Contains(change.Id)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var old = await ResolveAsync(resolver, change, SourceEvidenceSide.Old, cancellationToken).ConfigureAwait(false);
            var @new = await ResolveAsync(resolver, change, SourceEvidenceSide.New, cancellationToken).ConfigureAwait(false);
            fragments.Add(change.Id, new(old, @new));
        }

        return new(changeIds.ToArray(), fragments);
    }

    private static async Task<VerifiedSourceFragment> ResolveAsync(
        Func<ClassifiedChange, SourceEvidenceSide, CancellationToken, Task<VerifiedSourceFragment>> resolver,
        ClassifiedChange change,
        SourceEvidenceSide side,
        CancellationToken cancellationToken)
    {
        try
        {
            return await resolver(change, side, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            return new VerifiedSourceFragment(
                SourceLocationState.SourceUnavailable,
                side,
                null,
                null,
                null,
                0,
                0,
                false,
                ["Verified source resolution failed; normalized report evidence remains available."]);
        }
    }
}
