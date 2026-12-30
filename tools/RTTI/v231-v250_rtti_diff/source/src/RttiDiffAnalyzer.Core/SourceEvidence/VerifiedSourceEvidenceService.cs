using System.Text;
using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.SourceEvidence;

public sealed class VerifiedSourceEvidenceService
{
    public const int MaximumFragmentBytes = 32 * 1024;

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly DumpReadLimits _limits;

    public VerifiedSourceEvidenceService(DumpReadLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);
        _limits = limits;
    }

    public async Task<SourceEvidenceResult> ResolveAsync(
        SourceEvidenceRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (IsMissingSide(request.Change.ChangeKind, request.Side))
        {
            return Result(
                request,
                SourceLocationState.MissingSide,
                diagnostic: "This change kind has no source document on the requested side.");
        }

        var logicalPath = RttiLogicalDocumentResolver.Resolve(request.Change);
        if (logicalPath is null)
        {
            return Result(
                request,
                SourceLocationState.InvalidDocument,
                diagnostic: "The canonical entity does not resolve to a deterministic RTTI document.");
        }

        var candidates = CandidatePaths(request);
        string? firstActualHash = null;
        foreach (var candidate in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IRttiDocumentSource source;
            try
            {
                source = await DumpSourceFactory.OpenAsync(candidate, _limits, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception) when (IsCandidateFailure(exception))
            {
                continue;
            }

            firstActualHash ??= source.Fingerprint.ContentHash;
            if (!string.Equals(
                    source.Fingerprint.ContentHash,
                    request.ExpectedSource.ContentHash,
                    StringComparison.OrdinalIgnoreCase))
            {
                if (request.ExplicitPath is not null)
                {
                    return Result(
                        request,
                        SourceLocationState.SourceChanged,
                        actualContentHash: source.Fingerprint.ContentHash,
                        diagnostic: "The explicitly selected source fingerprint does not match the report.");
                }

                continue;
            }

            RttiDocument? document;
            try
            {
                document = await source.ReadDocumentAsync(logicalPath, cancellationToken).ConfigureAwait(false);
                if (document is null)
                {
                    return Result(
                        request,
                        SourceLocationState.InvalidDocument,
                        logicalPath,
                        actualContentHash: source.Fingerprint.ContentHash,
                        diagnostic: "The verified source does not contain the canonical logical document.");
                }

                var confirmation = await DumpSourceFactory.OpenAsync(candidate, _limits, cancellationToken).ConfigureAwait(false);
                if (!string.Equals(
                        confirmation.Fingerprint.ContentHash,
                        request.ExpectedSource.ContentHash,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return Result(
                        request,
                        SourceLocationState.SourceChanged,
                        actualContentHash: confirmation.Fingerprint.ContentHash,
                        diagnostic: "The source fingerprint changed while evidence was being read.");
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception) when (IsCandidateFailure(exception))
            {
                return Result(
                    request,
                    SourceLocationState.SourceUnavailable,
                    logicalPath,
                    actualContentHash: source.Fingerprint.ContentHash,
                    diagnostic: "The verified source could not be read; close state and retry.");
            }

            var location = RttiJsonEntityLocator.Locate(request.Change, logicalPath, document.Utf8Json);
            return new(
                location.State,
                request.Side,
                location.LogicalPath,
                location.Range,
                location.State == SourceLocationState.InvalidDocument ? null : document.Utf8Json,
                request.ExpectedSource.ContentHash,
                source.Fingerprint.ContentHash,
                location.Diagnostic);
        }

        return firstActualHash is null
            ? Result(
                request,
                SourceLocationState.SourceUnavailable,
                diagnostic: "No accessible candidate source is available for the requested report side.")
            : Result(
                request,
                SourceLocationState.SourceChanged,
                actualContentHash: firstActualHash,
                diagnostic: "Accessible candidate fingerprints do not match the report.");
    }

    public async Task<VerifiedSourceFragment> ResolveFragmentAsync(
        SourceEvidenceRequest request,
        int maximumBytes,
        CancellationToken cancellationToken)
    {
        if (maximumBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumBytes));
        }

        var result = await ResolveAsync(request, cancellationToken).ConfigureAwait(false);
        if (result.State != SourceLocationState.Exact ||
            result.Range is null ||
            result.Utf8Json is null)
        {
            return new(
                result.State,
                result.Side,
                result.LogicalPath,
                result.Range,
                null,
                0,
                0,
                false,
                [result.Diagnostic ?? "No exact verified source range is available."]);
        }

        var sourceText = StrictUtf8.GetString(result.Utf8Json);
        var start = CharacterOffset(sourceText, result.Range.StartLine, result.Range.StartColumn);
        var end = CharacterOffset(sourceText, result.Range.EndLine, result.Range.EndColumn);
        if (start < 0 || end < start || end > sourceText.Length)
        {
            return new(
                SourceLocationState.InvalidDocument,
                result.Side,
                result.LogicalPath,
                null,
                null,
                0,
                0,
                false,
                ["The proven source range is outside the verified document."]);
        }

        var fragmentBytes = StrictUtf8.GetBytes(sourceText[start..end]);
        var effectiveMaximum = Math.Min(maximumBytes, MaximumFragmentBytes);
        var emittedLength = Math.Min(fragmentBytes.Length, effectiveMaximum);
        while (emittedLength > 0)
        {
            try
            {
                _ = StrictUtf8.GetCharCount(fragmentBytes, 0, emittedLength);
                break;
            }
            catch (DecoderFallbackException)
            {
                emittedLength--;
            }
        }

        var truncated = emittedLength < fragmentBytes.Length;
        var limitations = new List<string>();
        if (maximumBytes > MaximumFragmentBytes)
        {
            limitations.Add($"Fragment limit capped at {MaximumFragmentBytes} UTF-8 bytes.");
        }

        if (truncated)
        {
            limitations.Add($"Verified source fragment truncated to {emittedLength} UTF-8 bytes.");
        }

        return new(
            result.State,
            result.Side,
            result.LogicalPath,
            result.Range,
            StrictUtf8.GetString(fragmentBytes, 0, emittedLength),
            fragmentBytes.Length,
            emittedLength,
            truncated,
            limitations);
    }

    private static IReadOnlyList<string> CandidatePaths(SourceEvidenceRequest request)
    {
        var paths = request.ExplicitPath is null
            ? request.CandidatePaths
            : [request.ExplicitPath];
        return paths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
    }

    private static bool IsMissingSide(ChangeKind changeKind, SourceEvidenceSide side) =>
        (changeKind == ChangeKind.Added && side == SourceEvidenceSide.Old) ||
        (changeKind == ChangeKind.Removed && side == SourceEvidenceSide.New);

    private static bool IsCandidateFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException;

    private static SourceEvidenceResult Result(
        SourceEvidenceRequest request,
        SourceLocationState state,
        string? logicalPath = null,
        SourceRange? range = null,
        byte[]? utf8Json = null,
        string? actualContentHash = null,
        string? diagnostic = null) => new(
            state,
            request.Side,
            logicalPath,
            range,
            utf8Json,
            request.ExpectedSource.ContentHash,
            actualContentHash,
            diagnostic);

    private static int CharacterOffset(string text, int line, int column)
    {
        if (line <= 0 || column <= 0)
        {
            return -1;
        }

        var currentLine = 1;
        var lineStart = 0;
        for (var index = 0; index < text.Length && currentLine < line; index++)
        {
            if (text[index] == '\n')
            {
                currentLine++;
                lineStart = index + 1;
            }
        }

        return currentLine == line ? lineStart + column - 1 : -1;
    }
}
