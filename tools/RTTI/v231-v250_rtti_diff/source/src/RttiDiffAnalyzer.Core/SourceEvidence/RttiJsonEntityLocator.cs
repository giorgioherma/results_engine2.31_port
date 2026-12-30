using System.Text;
using System.Text.Json;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.SourceEvidence;

public static class RttiJsonEntityLocator
{
    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = false,
        CommentHandling = JsonCommentHandling.Disallow,
        MaxDepth = 64,
    };

    public static SourceLocation Locate(
        ClassifiedChange change,
        string logicalPath,
        ReadOnlyMemory<byte> utf8Json)
    {
        ArgumentNullException.ThrowIfNull(change);
        ArgumentException.ThrowIfNullOrWhiteSpace(logicalPath);

        var expectedPath = RttiLogicalDocumentResolver.Resolve(change);
        if (!string.Equals(expectedPath, logicalPath, StringComparison.Ordinal))
        {
            return Invalid(logicalPath);
        }

        try
        {
            using var document = JsonDocument.Parse(utf8Json, DocumentOptions);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return Invalid(logicalPath);
            }

            return LocateValidated(change, logicalPath, utf8Json.Span, document.RootElement);
        }
        catch (JsonException)
        {
            return Invalid(logicalPath);
        }
        catch (InvalidDataException)
        {
            return Invalid(logicalPath);
        }
        catch (OverflowException)
        {
            return Invalid(logicalPath);
        }
    }

    private static SourceLocation LocateValidated(
        ClassifiedChange change,
        string logicalPath,
        ReadOnlySpan<byte> utf8Json,
        JsonElement root)
    {
        return change.EntityKind switch
        {
            RttiEntityKind.Class => LocateNamedRoot(change, logicalPath, utf8Json, root, "class:"),
            RttiEntityKind.Enum => LocateNamedRoot(change, logicalPath, utf8Json, root, "enum:", requireMembers: true),
            RttiEntityKind.Bitfield => LocateNamedRoot(change, logicalPath, utf8Json, root, "bitfield:", requireMembers: true),
            RttiEntityKind.Property => LocateNamedMember(change, logicalPath, utf8Json, root, "class:", "/property:", "props"),
            RttiEntityKind.EnumMember => LocateNamedMember(change, logicalPath, utf8Json, root, "enum:", "/member:", "members"),
            RttiEntityKind.BitfieldMember => LocateNamedMember(change, logicalPath, utf8Json, root, "bitfield:", "/member:", "members"),
            RttiEntityKind.Function => LocateFunction(change, logicalPath, utf8Json, root, isGlobal: false),
            RttiEntityKind.GlobalFunction => LocateFunction(change, logicalPath, utf8Json, root, isGlobal: true),
            _ => Invalid(logicalPath),
        };
    }

    private static SourceLocation LocateNamedRoot(
        ClassifiedChange change,
        string logicalPath,
        ReadOnlySpan<byte> utf8Json,
        JsonElement root,
        string prefix,
        bool requireMembers = false)
    {
        var expectedName = change.EntityPath[prefix.Length..];
        RequireRootName(root, expectedName);
        if (change.EntityKind == RttiEntityKind.Class)
        {
            RequireUnsignedInteger(root, "flags");
        }

        if (requireMembers)
        {
            _ = RequireArray(root, "members");
        }

        return Exact(logicalPath, FindObjectRange(utf8Json, arrayProperty: null, index: 0, string.Empty));
    }

    private static SourceLocation LocateNamedMember(
        ClassifiedChange change,
        string logicalPath,
        ReadOnlySpan<byte> utf8Json,
        JsonElement root,
        string prefix,
        string marker,
        string arrayProperty)
    {
        var markerIndex = change.EntityPath.IndexOf(marker, prefix.Length, StringComparison.Ordinal);
        var expectedOwner = change.EntityPath[prefix.Length..markerIndex];
        var expectedMember = change.EntityPath[(markerIndex + marker.Length)..];
        RequireRootName(root, expectedOwner);
        var array = RequireArray(root, arrayProperty);
        var candidates = new List<int>();
        var index = 0;
        foreach (var item in array.EnumerateArray())
        {
            RequireObject(item);
            var name = RequireText(item, "name");
            ValidateNamedMember(item, change.EntityKind);
            if (string.Equals(name, expectedMember, StringComparison.Ordinal))
            {
                candidates.Add(index);
            }

            index++;
        }

        return FromCandidates(logicalPath, utf8Json, arrayProperty, candidates);
    }

    private static SourceLocation LocateFunction(
        ClassifiedChange change,
        string logicalPath,
        ReadOnlySpan<byte> utf8Json,
        JsonElement root,
        bool isGlobal)
    {
        var expectedOwner = isGlobal ? "<global>" : OwnerFromFunctionPath(change.EntityPath);
        var expectedSignature = isGlobal
            ? change.EntityPath["global:".Length..]
            : change.EntityPath[(change.EntityPath.IndexOf("/function:", StringComparison.Ordinal) + "/function:".Length)..];
        if (!isGlobal)
        {
            RequireRootName(root, expectedOwner);
            RequireUnsignedInteger(root, "flags");
        }

        var functions = RequireArray(root, "funcs");
        var candidates = new List<int>();
        var index = 0;
        foreach (var function in functions.EnumerateArray())
        {
            RequireObject(function);
            if (string.Equals(BuildCanonicalSignature(expectedOwner, function), expectedSignature, StringComparison.Ordinal))
            {
                candidates.Add(index);
            }

            index++;
        }

        return FromCandidates(logicalPath, utf8Json, "funcs", candidates);
    }

    private static SourceLocation FromCandidates(
        string logicalPath,
        ReadOnlySpan<byte> utf8Json,
        string arrayProperty,
        IReadOnlyList<int> candidates)
    {
        if (candidates.Count == 0)
        {
            return new(
                SourceLocationState.DocumentOnly,
                logicalPath,
                null,
                "The logical document is proven, but no matching entity range is present.");
        }

        if (candidates.Count > 1)
        {
            return new(
                SourceLocationState.Ambiguous,
                logicalPath,
                null,
                "Multiple matching entity ranges are present; no first-match guess was used.");
        }

        var index = candidates[0];
        return Exact(logicalPath, FindObjectRange(utf8Json, arrayProperty, index, $"/{arrayProperty}/{index}"));
    }

    private static string OwnerFromFunctionPath(string entityPath)
    {
        const string prefix = "class:";
        var markerIndex = entityPath.IndexOf("/function:", prefix.Length, StringComparison.Ordinal);
        if (!entityPath.StartsWith(prefix, StringComparison.Ordinal) || markerIndex < 0)
        {
            throw new InvalidDataException("Invalid canonical class function path.");
        }

        return entityPath[prefix.Length..markerIndex];
    }

    private static string BuildCanonicalSignature(string owner, JsonElement function)
    {
        _ = RequireText(function, "fullName");
        var shortName = RequireText(function, "shortName");
        RequireUnsignedInteger(function, "flags");
        var parameterTypes = new List<string>();
        if (function.TryGetProperty("params", out var parameters))
        {
            if (parameters.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidDataException("Function params must be an array.");
            }

            foreach (var parameter in parameters.EnumerateArray())
            {
                RequireObject(parameter);
                _ = RequireText(parameter, "name");
                RequireUnsignedInteger(parameter, "flags");
                parameterTypes.Add(RequireType(parameter, "type"));
            }
        }

        var returnType = "Void";
        if (function.TryGetProperty("return", out var returnValue) && returnValue.ValueKind != JsonValueKind.Null)
        {
            RequireObject(returnValue);
            returnType = RequireType(returnValue, "type");
            RequireUnsignedInteger(returnValue, "flags");
        }

        return $"{owner}::{shortName}({string.Join(',', parameterTypes)})->{returnType}";
    }

    private static void RequireRootName(JsonElement root, string expectedName)
    {
        if (!string.Equals(RequireText(root, "name"), expectedName, StringComparison.Ordinal))
        {
            throw new InvalidDataException("Root name does not match the canonical owner.");
        }
    }

    private static JsonElement RequireArray(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException($"Required {propertyName} array is missing.");
        }

        return value;
    }

    private static string RequireText(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var value) ||
            value.ValueKind != JsonValueKind.String ||
            string.IsNullOrEmpty(value.GetString()))
        {
            throw new InvalidDataException($"Required {propertyName} text is missing.");
        }

        return value.GetString()!;
    }

    private static string RequireType(JsonElement parent, string propertyName)
    {
        var value = RequireText(parent, propertyName);
        if (!string.Equals(value, value.Trim(), StringComparison.Ordinal))
        {
            throw new InvalidDataException("RTTI type contains surrounding whitespace.");
        }

        return value;
    }

    private static void RequireObject(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("Expected a JSON object.");
        }
    }

    private static void ValidateNamedMember(JsonElement member, RttiEntityKind entityKind)
    {
        switch (entityKind)
        {
            case RttiEntityKind.Property:
                _ = RequireType(member, "type");
                RequireUnsignedInteger(member, "flags");
                break;
            case RttiEntityKind.EnumMember:
                RequireSignedInteger(member, "value");
                break;
            case RttiEntityKind.BitfieldMember:
                RequireSignedInteger(member, "bit");
                break;
            default:
                throw new InvalidDataException("Unsupported named RTTI member kind.");
        }
    }

    private static void RequireUnsignedInteger(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var value) ||
            value.ValueKind != JsonValueKind.Number ||
            !value.TryGetUInt64(out _))
        {
            throw new InvalidDataException($"Required {propertyName} unsigned integer is missing.");
        }
    }

    private static void RequireSignedInteger(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var value) ||
            value.ValueKind != JsonValueKind.Number ||
            !value.TryGetInt64(out _))
        {
            throw new InvalidDataException($"Required {propertyName} integer is missing.");
        }
    }

    private static SourceRange FindObjectRange(
        ReadOnlySpan<byte> utf8Json,
        string? arrayProperty,
        int index,
        string pointer)
    {
        var reader = new Utf8JsonReader(utf8Json, new JsonReaderOptions
        {
            AllowTrailingCommas = false,
            CommentHandling = JsonCommentHandling.Disallow,
            MaxDepth = 64,
        });

        if (arrayProperty is null)
        {
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                throw new InvalidDataException("JSON root is not an object.");
            }

            return ReadCurrentObjectRange(ref reader, utf8Json, pointer);
        }

        var targetArrayDepth = -1;
        var itemIndex = 0;
        string? pendingProperty = null;
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.PropertyName && reader.CurrentDepth == 1)
            {
                pendingProperty = reader.GetString();
                continue;
            }

            if (reader.TokenType == JsonTokenType.StartArray &&
                reader.CurrentDepth == 1 &&
                string.Equals(pendingProperty, arrayProperty, StringComparison.Ordinal))
            {
                targetArrayDepth = reader.CurrentDepth;
                pendingProperty = null;
                continue;
            }

            if (targetArrayDepth >= 0 &&
                reader.TokenType == JsonTokenType.StartObject &&
                reader.CurrentDepth == targetArrayDepth + 1)
            {
                if (itemIndex == index)
                {
                    return ReadCurrentObjectRange(ref reader, utf8Json, pointer);
                }

                itemIndex++;
            }

            if (targetArrayDepth >= 0 &&
                reader.TokenType == JsonTokenType.EndArray &&
                reader.CurrentDepth == targetArrayDepth)
            {
                break;
            }
        }

        throw new InvalidDataException("The proven JSON candidate range could not be indexed.");
    }

    private static SourceRange ReadCurrentObjectRange(
        ref Utf8JsonReader reader,
        ReadOnlySpan<byte> utf8Json,
        string pointer)
    {
        var start = checked((int)reader.TokenStartIndex);
        var nesting = 1;
        while (nesting > 0 && reader.Read())
        {
            if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
            {
                nesting++;
            }
            else if (reader.TokenType is JsonTokenType.EndObject or JsonTokenType.EndArray)
            {
                nesting--;
            }
        }

        if (nesting != 0)
        {
            throw new InvalidDataException("JSON object range is incomplete.");
        }

        var end = checked((int)reader.BytesConsumed);
        var (startLine, startColumn) = LocateLineColumn(utf8Json, start);
        var (endLine, endColumn) = LocateLineColumn(utf8Json, end);
        return new(pointer, startLine, startColumn, endLine, endColumn);
    }

    private static (int Line, int Column) LocateLineColumn(ReadOnlySpan<byte> utf8Json, int offset)
    {
        var line = 1;
        var lineStart = 0;
        for (var index = 0; index < offset; index++)
        {
            if (utf8Json[index] == (byte)'\n')
            {
                line++;
                lineStart = index + 1;
            }
        }

        var column = Encoding.UTF8.GetCharCount(utf8Json[lineStart..offset]) + 1;
        return (line, column);
    }

    private static SourceLocation Exact(string logicalPath, SourceRange range) =>
        new(SourceLocationState.Exact, logicalPath, range, null);

    private static SourceLocation Invalid(string logicalPath) =>
        new(
            SourceLocationState.InvalidDocument,
            logicalPath,
            null,
            "The selected JSON document does not satisfy the RTTI adapter contract.");
}
