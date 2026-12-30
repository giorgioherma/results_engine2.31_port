using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Parsing;

namespace RttiDiffAnalyzer.Cli.Gui;

public sealed record SourceValidationResult(
    bool IsValid,
    InputIdentity? Identity,
    SourceEntityCounts? Counts,
    string? Diagnostic)
{
    public static SourceValidationResult Valid(InputIdentity identity, SourceEntityCounts counts) =>
        new(true, identity, counts, null);

    public static SourceValidationResult Invalid(string diagnostic) =>
        new(false, null, null, diagnostic);
}

public interface ISourceValidationService
{
    Task<SourceValidationResult> ValidateAsync(
        string path,
        string? declaredLabel,
        CancellationToken cancellationToken);
}

public sealed class SourceValidationService : ISourceValidationService
{
    public async Task<SourceValidationResult> ValidateAsync(
        string path,
        string? declaredLabel,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        try
        {
            var source = await DumpSourceFactory.OpenAsync(path, DumpReadLimits.Default, cancellationToken).ConfigureAwait(false);
            var result = await RttiDumperReader.LoadAsync(source, declaredLabel, cancellationToken).ConfigureAwait(false);
            return SourceValidationResult.Valid(
                result.Identity,
                new(
                    result.Snapshot.Classes.Count,
                    result.Snapshot.Enums.Count,
                    result.Snapshot.Bitfields.Count,
                    result.Snapshot.GlobalFunctions.Count));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or RttiSchemaException)
        {
            return SourceValidationResult.Invalid(exception.Message);
        }
    }
}
