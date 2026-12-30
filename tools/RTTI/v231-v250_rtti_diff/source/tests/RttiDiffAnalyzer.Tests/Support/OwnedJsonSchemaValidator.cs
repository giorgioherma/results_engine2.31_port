using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace RttiDiffAnalyzer.Tests.Support;

internal static class OwnedJsonSchemaValidator
{
    private static readonly HashSet<string> SupportedKeywords = new(StringComparer.Ordinal)
    {
        "$schema", "$id", "title", "description", "type", "const", "enum", "required", "properties",
        "additionalProperties", "items", "minItems", "maxItems", "minimum", "maximum", "minLength",
        "maxLength", "pattern",
    };

    public static IReadOnlyList<string> Validate(JsonNode instance, JsonNode schema)
    {
        var errors = new List<string>();
        ValidateNode(instance, schema.AsObject(), "$", errors);
        return errors;
    }

    private static void ValidateNode(JsonNode? instance, JsonObject schema, string path, List<string> errors)
    {
        foreach (var keyword in schema.Select(item => item.Key))
            if (!SupportedKeywords.Contains(keyword))
                throw new NotSupportedException($"Unsupported owned-schema keyword '{keyword}'.");

        if (schema["type"] is JsonNode type && !MatchesType(instance, type))
        {
            errors.Add($"{path}: type mismatch.");
            return;
        }
        if (schema["const"] is JsonNode constant && !JsonNode.DeepEquals(instance, constant))
            errors.Add($"{path}: const mismatch.");
        if (schema["enum"] is JsonArray values && !values.Any(value => JsonNode.DeepEquals(instance, value)))
            errors.Add($"{path}: value is not in enum.");

        if (instance is JsonObject objectValue)
        {
            var properties = schema["properties"] as JsonObject ?? new JsonObject();
            if (schema["required"] is JsonArray required)
                foreach (var name in required.Select(value => value!.GetValue<string>()))
                    if (!objectValue.ContainsKey(name)) errors.Add($"{path}: required property '{name}' is missing.");
            if (schema["additionalProperties"]?.GetValue<bool>() == false)
                foreach (var name in objectValue.Select(item => item.Key))
                    if (!properties.ContainsKey(name)) errors.Add($"{path}: additional property '{name}' is forbidden.");
            foreach (var property in properties)
                if (objectValue.TryGetPropertyValue(property.Key, out var child) && property.Value is JsonObject childSchema)
                    ValidateNode(child, childSchema, $"{path}.{property.Key}", errors);
        }

        if (instance is JsonArray arrayValue)
        {
            if (schema["minItems"] is JsonValue min && arrayValue.Count < min.GetValue<int>())
                errors.Add($"{path}: too few items.");
            if (schema["maxItems"] is JsonValue max && arrayValue.Count > max.GetValue<int>())
                errors.Add($"{path}: too many items.");
            if (schema["items"] is JsonObject itemSchema)
                for (var index = 0; index < arrayValue.Count; index++)
                    ValidateNode(arrayValue[index], itemSchema, $"{path}[{index}]", errors);
        }

        if (instance is JsonValue value)
        {
            if (value.TryGetValue<string>(out var text))
            {
                if (schema["minLength"] is JsonValue min && text.Length < min.GetValue<int>()) errors.Add($"{path}: string is too short.");
                if (schema["maxLength"] is JsonValue max && text.Length > max.GetValue<int>()) errors.Add($"{path}: string is too long.");
                if (schema["pattern"] is JsonValue pattern && !Regex.IsMatch(text, pattern.GetValue<string>(), RegexOptions.CultureInvariant))
                    errors.Add($"{path}: string does not match pattern.");
            }
            if (value.TryGetValue<long>(out var number))
            {
                if (schema["minimum"] is JsonValue min && number < min.GetValue<long>()) errors.Add($"{path}: number is too small.");
                if (schema["maximum"] is JsonValue max && number > max.GetValue<long>()) errors.Add($"{path}: number is too large.");
            }
        }
    }

    private static bool MatchesType(JsonNode? value, JsonNode type) => type is JsonArray types
        ? types.Any(item => MatchesType(value, item!))
        : type.GetValue<string>() switch
        {
            "null" => value is null,
            "object" => value is JsonObject,
            "array" => value is JsonArray,
            "string" => value is JsonValue stringValue && stringValue.TryGetValue<string>(out _),
            "integer" => value is JsonValue integerValue && integerValue.TryGetValue<long>(out _),
            "number" => value is JsonValue numberValue && (numberValue.TryGetValue<long>(out _) || numberValue.TryGetValue<double>(out _)),
            "boolean" => value is JsonValue booleanValue && booleanValue.TryGetValue<bool>(out _),
            var unsupported => throw new NotSupportedException($"Unsupported owned-schema type '{unsupported}'."),
        };
}
