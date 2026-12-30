using System.Text.Json.Serialization;

namespace RttiDiffAnalyzer.Parsing;

internal sealed class ClassDto
{
    [JsonPropertyName("parent")]
    public string? Parent { get; init; }

    [JsonRequired]
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonRequired]
    [JsonPropertyName("flags")]
    public ulong Flags { get; init; }

    [JsonPropertyName("props")]
    public List<PropertyDto>? Properties { get; init; }

    [JsonPropertyName("funcs")]
    public List<FunctionDto>? Functions { get; init; }
}

internal sealed class PropertyDto
{
    [JsonRequired]
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    [JsonRequired]
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonPropertyName("group")]
    public string? Group { get; init; }

    [JsonRequired]
    [JsonPropertyName("flags")]
    public ulong Flags { get; init; }
}

internal sealed class FunctionDto
{
    [JsonRequired]
    [JsonPropertyName("fullName")]
    public string? FullName { get; init; }

    [JsonRequired]
    [JsonPropertyName("shortName")]
    public string? ShortName { get; init; }

    [JsonPropertyName("return")]
    public ReturnDto? Return { get; init; }

    [JsonPropertyName("index")]
    public int? Index { get; init; }

    [JsonRequired]
    [JsonPropertyName("flags")]
    public ulong Flags { get; init; }

    [JsonPropertyName("params")]
    public List<ParameterDto>? Parameters { get; init; }
}

internal sealed class ParameterDto
{
    [JsonRequired]
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    [JsonRequired]
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonRequired]
    [JsonPropertyName("flags")]
    public ulong Flags { get; init; }
}

internal sealed class ReturnDto
{
    [JsonRequired]
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    [JsonRequired]
    [JsonPropertyName("flags")]
    public ulong Flags { get; init; }
}

internal sealed class EnumDto
{
    [JsonRequired]
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonRequired]
    [JsonPropertyName("members")]
    public List<EnumMemberDto>? Members { get; init; }
}

internal sealed class EnumMemberDto
{
    [JsonRequired]
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonRequired]
    [JsonPropertyName("value")]
    public long Value { get; init; }
}

internal sealed class BitfieldDto
{
    [JsonRequired]
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonRequired]
    [JsonPropertyName("members")]
    public List<BitfieldMemberDto>? Members { get; init; }
}

internal sealed class BitfieldMemberDto
{
    [JsonRequired]
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    [JsonRequired]
    [JsonPropertyName("bit")]
    public long Bit { get; init; }
}

internal sealed class GlobalsDto
{
    [JsonRequired]
    [JsonPropertyName("funcs")]
    public List<FunctionDto>? Functions { get; init; }
}
