using System.Text.Json;
using System.Text.Json.Serialization;
using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Parsing;

public sealed record SnapshotLoadResult(RttiSnapshot Snapshot, InputIdentity Identity);

public static class RttiDumperReader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        MaxDepth = 64,
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
        NumberHandling = JsonNumberHandling.Strict,
    };

    public static async Task<SnapshotLoadResult> LoadAsync(
        IRttiDocumentSource source,
        string? declaredLabel,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);

        var classes = new Dictionary<string, RttiClass>(StringComparer.Ordinal);
        var enums = new Dictionary<string, RttiEnum>(StringComparer.Ordinal);
        var bitfields = new Dictionary<string, RttiBitfield>(StringComparer.Ordinal);
        var globals = new List<RttiFunction>();
        var sawClasses = false;
        var sawEnums = false;
        var sawBitfields = false;
        var sawGlobals = false;

        await foreach (var document in source.ReadDocumentsAsync(cancellationToken).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (document.LogicalPath.StartsWith("json/classes/", StringComparison.Ordinal))
                {
                    sawClasses = true;
                    var dto = Deserialize<ClassDto>(document);
                    var item = ConvertClass(dto, document.LogicalPath);
                    ValidateFileName(document.LogicalPath, item.Name);
                    AddUnique(classes, item.Name, item, document.LogicalPath);
                }
                else if (document.LogicalPath.StartsWith("json/enums/", StringComparison.Ordinal))
                {
                    sawEnums = true;
                    var dto = Deserialize<EnumDto>(document);
                    var item = ConvertEnum(dto, document.LogicalPath);
                    ValidateFileName(document.LogicalPath, item.Name);
                    AddUnique(enums, item.Name, item, document.LogicalPath);
                }
                else if (document.LogicalPath.StartsWith("json/bitfields/", StringComparison.Ordinal))
                {
                    sawBitfields = true;
                    var dto = Deserialize<BitfieldDto>(document);
                    var item = ConvertBitfield(dto, document.LogicalPath);
                    ValidateFileName(document.LogicalPath, item.Name);
                    AddUnique(bitfields, item.Name, item, document.LogicalPath);
                }
                else if (string.Equals(document.LogicalPath, "json/globals.json", StringComparison.Ordinal))
                {
                    if (sawGlobals)
                    {
                        throw new RttiSchemaException(document.LogicalPath, "duplicate globals document");
                    }

                    sawGlobals = true;
                    var dto = Deserialize<GlobalsDto>(document);
                    globals.AddRange((dto.Functions ?? throw Failure(document.LogicalPath, "missing funcs array"))
                        .Select(function => ConvertFunction(function, document.LogicalPath)));
                }
                else
                {
                    throw new RttiSchemaException(document.LogicalPath, "unknown JSON category");
                }
            }
            catch (RttiSchemaException)
            {
                throw;
            }
            catch (JsonException exception)
            {
                throw new RttiSchemaException(document.LogicalPath, exception.Message, exception);
            }
            catch (NotSupportedException exception)
            {
                throw new RttiSchemaException(document.LogicalPath, exception.Message, exception);
            }
        }

        RequireRoot(sawClasses, "json/classes");
        RequireRoot(sawEnums, "json/enums");
        RequireRoot(sawBitfields, "json/bitfields");
        RequireRoot(sawGlobals, "json/globals.json");

        var snapshot = new RttiSnapshot(classes, enums, bitfields, globals);
        var identity = new InputIdentity(
            source.DisplayName,
            declaredLabel,
            false,
            source.SourceKind,
            source.Fingerprint.ContainerHash,
            source.Fingerprint.ContentHash,
            ToolInfo.AdapterSchemaVersion);
        return new(snapshot, identity);
    }

    private static T Deserialize<T>(RttiDocument document) =>
        JsonSerializer.Deserialize<T>(document.Utf8Json, JsonOptions)
        ?? throw Failure(document.LogicalPath, "JSON root cannot be null");

    private static RttiClass ConvertClass(ClassDto dto, string path)
    {
        var name = RequireText(dto.Name, path, "name");
        var properties = ConvertProperties(dto.Properties, path);

        var functions = (dto.Functions ?? []).Select(function => ConvertFunction(function, path)).ToArray();
        return new(name, dto.Parent, dto.Flags, properties, functions);
    }

    private static RttiProperty[] ConvertProperties(IEnumerable<PropertyDto>? source, string path)
    {
        var retainedByName = new Dictionary<string, RttiProperty>(StringComparer.Ordinal);
        var properties = new List<RttiProperty>();

        foreach (var property in source ?? [])
        {
            var candidate = new RttiProperty(
                RequireText(property.Name, path, "property name"),
                RequireType(property.Type, path),
                property.Group,
                property.Flags);

            if (retainedByName.TryGetValue(candidate.Name, out var existing))
            {
                if (existing != candidate)
                {
                    throw Failure(path, $"duplicate property name '{candidate.Name}' has conflicting metadata");
                }

                continue;
            }

            retainedByName.Add(candidate.Name, candidate);
            properties.Add(candidate);
        }

        return [.. properties];
    }

    private static RttiFunction ConvertFunction(FunctionDto dto, string path)
    {
        var parameters = (dto.Parameters ?? []).Select(parameter => new RttiParameter(
            RequireText(parameter.Name, path, "parameter name"),
            RequireType(parameter.Type, path),
            parameter.Flags)).ToArray();
        var returnValue = dto.Return is null ? null : new RttiReturn(RequireType(dto.Return.Type, path), dto.Return.Flags);
        return new(
            RequireText(dto.ShortName, path, "shortName"),
            RequireText(dto.FullName, path, "fullName"),
            parameters,
            returnValue,
            dto.Flags,
            dto.Index);
    }

    private static RttiEnum ConvertEnum(EnumDto dto, string path)
    {
        var members = (dto.Members ?? throw Failure(path, "missing members array"))
            .Select(member => new RttiNamedValue(RequireText(member.Name, path, "member name"), member.Value))
            .ToArray();
        return new(RequireText(dto.Name, path, "name"), members);
    }

    private static RttiBitfield ConvertBitfield(BitfieldDto dto, string path)
    {
        var members = (dto.Members ?? throw Failure(path, "missing members array"))
            .Select(member => new RttiNamedValue(RequireText(member.Name, path, "member name"), member.Bit))
            .ToArray();
        EnsureUnique(members.Select(member => member.Name), path, "member");
        return new(RequireText(dto.Name, path, "name"), members);
    }

    private static string RequireText(string? value, string path, string field)
    {
        if (string.IsNullOrEmpty(value))
        {
            throw Failure(path, $"missing or empty {field}");
        }

        return value;
    }

    private static string RequireType(string? value, string path)
    {
        var type = RequireText(value, path, "type");
        if (!string.Equals(type, type.Trim(), StringComparison.Ordinal))
        {
            throw Failure(path, "type contains surrounding whitespace");
        }

        return type;
    }

    private static void ValidateFileName(string path, string entityName)
    {
        var fileName = Path.GetFileNameWithoutExtension(path);
        if (!string.Equals(fileName, entityName, StringComparison.Ordinal))
        {
            throw Failure(path, $"file name '{fileName}' does not match entity name '{entityName}'");
        }
    }

    private static void AddUnique<T>(Dictionary<string, T> target, string name, T value, string path)
    {
        if (!target.TryAdd(name, value))
        {
            throw Failure(path, $"duplicate entity name '{name}'");
        }
    }

    private static void EnsureUnique(IEnumerable<string> names, string path, string kind)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in names)
        {
            if (!seen.Add(name))
            {
                throw Failure(path, $"duplicate {kind} name '{name}'");
            }
        }
    }

    private static void RequireRoot(bool seen, string path)
    {
        if (!seen)
        {
            throw Failure(path, "required RTTI root is missing");
        }
    }

    private static RttiSchemaException Failure(string path, string reason) => new(path, reason);
}
