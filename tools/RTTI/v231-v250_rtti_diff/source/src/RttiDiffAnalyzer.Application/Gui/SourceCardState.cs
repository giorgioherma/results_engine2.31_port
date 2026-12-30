using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Cli.Gui;

public enum SourceValidationStatus
{
    NotChecked,
    Checking,
    Valid,
    Invalid,
}

public sealed record SourceEntityCounts(int Classes, int Enums, int Bitfields, int GlobalFunctions)
{
    public int Total => Classes + Enums + Bitfields + GlobalFunctions;
}

public sealed record SourceCardState(
    long Generation,
    string? Path,
    string? DeclaredLabel,
    DumpSourceKind? SourceKind,
    SourceValidationStatus Status,
    InputIdentity? Identity,
    SourceEntityCounts? Counts,
    string? Diagnostic)
{
    public static SourceCardState NotChecked(long generation) =>
        new(generation, null, null, null, SourceValidationStatus.NotChecked, null, null, null);

    public static SourceCardState Checking(long generation, string path, string? declaredLabel) =>
        new(generation, path, declaredLabel, null, SourceValidationStatus.Checking, null, null, null);

    public static SourceCardState Valid(
        long generation,
        string path,
        string? declaredLabel,
        SourceValidationResult validation) =>
        new(generation, path, declaredLabel, validation.Identity!.SourceKind, SourceValidationStatus.Valid,
            validation.Identity, validation.Counts, null);

    public static SourceCardState Invalid(
        long generation,
        string path,
        string? declaredLabel,
        string diagnostic) =>
        new(generation, path, declaredLabel, null, SourceValidationStatus.Invalid, null, null, diagnostic);
}
