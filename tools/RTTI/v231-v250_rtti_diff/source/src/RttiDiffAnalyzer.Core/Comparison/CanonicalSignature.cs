using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Comparison;

public static class CanonicalSignature
{
    public static string Create(string? owner, RttiFunction function)
    {
        ArgumentNullException.ThrowIfNull(function);

        var parameterTypes = function.Parameters.Select(parameter => ValidateType(parameter.Type));
        var returnType = function.Return is null ? "Void" : ValidateType(function.Return.Type);
        var canonicalOwner = owner ?? "<global>";

        return $"{canonicalOwner}::{function.ShortName}({string.Join(',', parameterTypes)})->{returnType}";
    }

    private static string ValidateType(string type)
    {
        if (string.IsNullOrEmpty(type) || !string.Equals(type, type.Trim(), StringComparison.Ordinal))
        {
            throw new ArgumentException("RTTI type names must be non-empty and have no surrounding whitespace.", nameof(type));
        }

        return type;
    }
}
