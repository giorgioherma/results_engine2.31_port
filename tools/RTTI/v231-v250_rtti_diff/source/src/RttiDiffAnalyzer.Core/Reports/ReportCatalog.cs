using System.Security.Cryptography;
using System.Text.Json;
using RttiDiffAnalyzer.Model;
using RttiDiffAnalyzer.Reporting;

namespace RttiDiffAnalyzer.Reports;

/// <summary>Discovers immediate report directories without following links or opening dump sources.</summary>
public static class ReportCatalog
{
    public const string ManifestFileName = "rtti-diff-manifest.json";
    internal const string CanonicalFileName = "rtti-diff-report.json";

    public static async Task<IReadOnlyList<ReportDescriptor>> ScanAsync(string reportsRoot, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reportsRoot);
        cancellationToken.ThrowIfCancellationRequested();
        var root = Path.GetFullPath(reportsRoot);
        EnsureNoReparsePoints(root);
        var directories = Directory.GetDirectories(root);
        var reports = new List<ReportDescriptor>();
        foreach (var directory in directories.OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            reports.Add(await InspectAsync(directory, cancellationToken).ConfigureAwait(false));
        }
        return reports.AsReadOnly();
    }

    public static async Task<ReportDescriptor> InspectAsync(string reportDirectory, CancellationToken cancellationToken)
    {
        var directory = Path.GetFullPath(reportDirectory);
        var descriptor = new ReportDescriptor(directory, Path.GetFileName(Path.TrimEndingDirectorySeparator(directory)),
            ReportIntegrityState.Valid, Array.Empty<string>(), Array.Empty<OutputArtifact>());
        var currentArtifact = ManifestFileName;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var manifestPath = ResolveArtifactPath(directory, ManifestFileName);
            await using var manifest = OpenRead(manifestPath);
            using var document = await JsonDocument.ParseAsync(manifest, cancellationToken: cancellationToken).ConfigureAwait(false);
            var root = document.RootElement;
            ReportJson.RequireSchema(root);
            var sources = root.GetProperty("sources");
            descriptor = descriptor with
            {
                Tool = ReportJson.ReadTool(root.GetProperty("tool")),
                OldSource = ReportJson.ReadSource(sources.GetProperty("old")),
                NewSource = ReportJson.ReadSource(sources.GetProperty("new")),
                GeneratedAtUtc = root.GetProperty("generatedAtUtc").GetDateTimeOffset(),
            };
            var artifacts = new List<OutputArtifact>();
            var paths = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            foreach (var item in root.GetProperty("artifacts").EnumerateArray())
            {
                var name = ReportJson.String(item, "fileName");
                var path = ResolveArtifactPath(directory, name);
                if (!paths.Add(path) || string.Equals(path, manifestPath, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Duplicate or recursive artifact path.");
                var length = item.GetProperty("byteLength").GetInt64();
                var hash = ReportJson.String(item, "sha256");
                if (length < 0 || hash.Length != 64 || !hash.All(Uri.IsHexDigit))
                    throw new InvalidDataException("Invalid artifact length or SHA-256 metadata.");
                artifacts.Add(new(name, length, hash));
            }
            descriptor = descriptor with { Artifacts = artifacts.AsReadOnly() };
            // Resolve every path before opening artifacts: an unsafe inventory is never partially trusted.
            foreach (var artifact in artifacts)
            {
                currentArtifact = artifact.FileName;
                await using var stream = OpenRead(ResolveArtifactPath(directory, artifact.FileName));
                await VerifyAsync(stream, artifact, cancellationToken).ConfigureAwait(false);
                if (string.Equals(artifact.FileName, CanonicalFileName, StringComparison.Ordinal))
                {
                    stream.Position = 0;
                    using var canonical = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
                        .ConfigureAwait(false);
                    ReportJson.RequireSchema(canonical.RootElement);
                    _ = canonical.RootElement.GetProperty("tool");
                    _ = canonical.RootElement.GetProperty("sources");
                    _ = canonical.RootElement.GetProperty("summary");
                    _ = canonical.RootElement.GetProperty("changes");
                }
            }
            return descriptor;
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return Invalid(descriptor, ReportIntegrityState.Missing,
                $"Missing artifact '{SafeArtifactName(currentArtifact)}'.");
        }
        catch (UnauthorizedAccessException)
        {
            return Invalid(descriptor, ReportIntegrityState.Corrupt,
                $"Artifact '{SafeArtifactName(currentArtifact)}' is inaccessible.");
        }
        catch (IOException)
        {
            return Invalid(descriptor, ReportIntegrityState.Corrupt,
                $"Artifact '{SafeArtifactName(currentArtifact)}' is inaccessible or unreadable.");
        }
        catch (JsonException)
        {
            return Invalid(descriptor, ReportIntegrityState.Corrupt,
                $"Artifact '{SafeArtifactName(currentArtifact)}' contains invalid JSON.");
        }
        catch (Exception exception) when (exception is InvalidDataException or InvalidOperationException or KeyNotFoundException or FormatException or ArgumentException)
        {
            return Invalid(descriptor, ReportIntegrityState.Corrupt,
                $"Artifact '{SafeArtifactName(currentArtifact)}': {exception.Message}");
        }
    }

    private static ReportDescriptor Invalid(ReportDescriptor descriptor, ReportIntegrityState state, string diagnostic) =>
        descriptor with { State = state, Diagnostics = Array.AsReadOnly(new[] { diagnostic }) };

    private static string SafeArtifactName(string value)
    {
        var normalized = value.Replace('\\', '/');
        var name = normalized[(normalized.LastIndexOf('/') + 1)..];
        if (string.IsNullOrWhiteSpace(name) || name.Length > 160) return "untrusted-artifact";
        return new string(name.Select(character => char.IsControl(character) ? '?' : character).ToArray());
    }

    internal static string ResolveArtifactPath(string directory, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || Path.IsPathRooted(name) || name.Contains(':') || name.Contains('\0'))
            throw new InvalidDataException("Unsafe artifact path.");
        var segments = name.Replace('\\', '/').Split('/');
        if (segments.Any(segment => segment.Length == 0 || segment is "." or ".." || segment.EndsWith(' ') || segment.EndsWith('.')))
            throw new InvalidDataException("Unsafe artifact path.");
        var root = Path.GetFullPath(directory);
        var fullPath = Path.GetFullPath(Path.Combine(root, Path.Combine(segments)));
        var prefix = Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!fullPath.StartsWith(prefix, comparison)) throw new InvalidDataException("Artifact path escapes report directory.");
        EnsureNoReparsePoints(fullPath);
        return fullPath;
    }

    private static void EnsureNoReparsePoints(string path)
    {
        for (var current = Path.GetFullPath(path); current is not null; current = Path.GetDirectoryName(current))
        {
            try
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Reparse-point report paths are not read.");
            }
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
            {
                // A missing leaf is reported by the subsequent file open; still check its ancestors.
            }
        }
    }

    internal static FileStream OpenRead(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);

    internal static async Task VerifyAsync(Stream stream, OutputArtifact artifact, CancellationToken cancellationToken)
    {
        if (stream.Length != artifact.ByteLength) throw new InvalidDataException("Byte-length mismatch with manifest.");
        var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
        if (!string.Equals(hash, artifact.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("SHA-256 mismatch with manifest.");
    }
}

internal static class ReportJson
{
    internal static void RequireSchema(JsonElement root)
    {
        if (String(root, "schemaVersion") != "1.0") throw new InvalidDataException("Unsupported report schema; expected 1.0.");
    }

    internal static string String(JsonElement element, string property) => element.GetProperty(property).GetString()
        ?? throw new InvalidDataException($"Required report field '{property}' is null.");

    internal static string? NullableString(JsonElement element, string property) => element.GetProperty(property).GetString();

    internal static T EnumValue<T>(JsonElement element, string property) where T : struct, Enum
    {
        var value = String(element, property);
        if (!Enum.GetNames<T>().Contains(value, StringComparer.Ordinal) || !Enum.TryParse<T>(value, out var parsed))
            throw new InvalidDataException($"Invalid report enum field '{property}'.");
        return parsed;
    }

    internal static ToolMetadata ReadTool(JsonElement element) => new(String(element, "name"), String(element, "version"), String(element, "ruleSetVersion"));

    internal static InputIdentity ReadSource(JsonElement element) => new(String(element, "displayName"), NullableString(element, "declaredLabel"),
        element.GetProperty("labelVerified").GetBoolean(), EnumValue<DumpSourceKind>(element, "sourceKind"), NullableString(element, "containerHash"),
        String(element, "contentHash"), String(element, "adapterSchemaVersion"));
}
