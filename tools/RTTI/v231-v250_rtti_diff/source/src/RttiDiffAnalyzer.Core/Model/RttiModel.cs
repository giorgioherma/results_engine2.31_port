namespace RttiDiffAnalyzer.Model;

public sealed record RttiSnapshot(
    IReadOnlyDictionary<string, RttiClass> Classes,
    IReadOnlyDictionary<string, RttiEnum> Enums,
    IReadOnlyDictionary<string, RttiBitfield> Bitfields,
    IReadOnlyList<RttiFunction> GlobalFunctions);

public sealed record RttiClass(
    string Name,
    string? Parent,
    ulong Flags,
    IReadOnlyList<RttiProperty> Properties,
    IReadOnlyList<RttiFunction> Functions);

public sealed record RttiProperty(
    string Name,
    string Type,
    string? Group,
    ulong Flags);

public sealed record RttiFunction(
    string ShortName,
    string FullName,
    IReadOnlyList<RttiParameter> Parameters,
    RttiReturn? Return,
    ulong Flags,
    int? Index);

public sealed record RttiParameter(string Name, string Type, ulong Flags);

public sealed record RttiReturn(string Type, ulong Flags);

public sealed record RttiEnum(string Name, IReadOnlyList<RttiNamedValue> Members);

public sealed record RttiBitfield(string Name, IReadOnlyList<RttiNamedValue> Members);

public sealed record RttiNamedValue(string Name, long Value);
