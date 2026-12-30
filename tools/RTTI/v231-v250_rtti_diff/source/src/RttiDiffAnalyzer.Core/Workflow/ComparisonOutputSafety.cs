using System.Text.Json;

namespace RttiDiffAnalyzer.Workflow;

public static class ComparisonOutputSafety
{
    private const string LegacyProductName = "RTTI Diff Analyzer";

    public static void Validate(ComparisonWorkflowRequest request)
    {
        var output = Normalize(request.OutputDirectory);
        ValidateNoIntersection(output, request.OldPath, "old");
        ValidateNoIntersection(output, request.NewPath, "new");

        if (!request.Overwrite) return;
        if (File.Exists(output))
        {
            throw new IOException($"Refusing to overwrite a file path: {output}");
        }
        if (Directory.Exists(output) && !HasRecognizedManifest(output))
        {
            throw new IOException($"Refusing to overwrite a directory that is not a recognized {ToolInfo.ProductName} report set.");
        }
    }

    private static void ValidateNoIntersection(string output, string inputPath, string label)
    {
        var input = Normalize(inputPath);
        var intersects = Directory.Exists(input)
            ? IsSameOrDescendant(output, input) || IsSameOrDescendant(input, output)
            : IsSameOrDescendant(input, output);
        if (intersects)
        {
            throw new IOException($"The output directory must not intersect the {label} input path.");
        }
    }

    private static bool HasRecognizedManifest(string output)
    {
        var path = Path.Combine(output, "rtti-diff-manifest.json");
        if (!File.Exists(path)) return false;
        try
        {
            using var stream = File.OpenRead(path);
            using var document = JsonDocument.Parse(stream);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("schemaVersion", out var schema) &&
                schema.ValueKind == JsonValueKind.String &&
                string.Equals(schema.GetString(), ToolInfo.ReportSchemaVersion, StringComparison.Ordinal) &&
                root.TryGetProperty("tool", out var tool) &&
                tool.ValueKind == JsonValueKind.Object &&
                tool.TryGetProperty("name", out var name) &&
                name.ValueKind == JsonValueKind.String &&
                (string.Equals(name.GetString(), ToolInfo.ProductName, StringComparison.Ordinal) ||
                    string.Equals(name.GetString(), LegacyProductName, StringComparison.Ordinal)) &&
                root.TryGetProperty("artifacts", out var artifacts) &&
                artifacts.ValueKind == JsonValueKind.Array;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static bool IsSameOrDescendant(string candidate, string ancestor)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (string.Equals(candidate, ancestor, comparison)) return true;
        var prefix = ancestor.EndsWith(Path.DirectorySeparatorChar) || ancestor.EndsWith(Path.AltDirectorySeparatorChar)
            ? ancestor
            : ancestor + Path.DirectorySeparatorChar;
        return candidate.StartsWith(prefix, comparison);
    }
}
