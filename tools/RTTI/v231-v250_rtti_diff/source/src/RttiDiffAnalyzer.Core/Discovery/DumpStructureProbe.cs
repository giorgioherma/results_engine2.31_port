using System.IO.Compression;
using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Discovery;

public static class DumpStructureProbe
{
    public static Task<DumpStructureProbeResult> ProbeAsync(
        string path,
        DumpSourceKind sourceKind,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var result = sourceKind switch
            {
                DumpSourceKind.Directory => ProbeDirectory(Path.GetFullPath(path), cancellationToken),
                DumpSourceKind.Zip => ProbeZip(Path.GetFullPath(path), cancellationToken),
                _ => DumpStructureProbeResult.Invalid($"Unsupported dump source kind: {sourceKind}."),
            };
            return Task.FromResult(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return Task.FromResult(DumpStructureProbeResult.Invalid(exception.Message));
        }
    }

    private static DumpStructureProbeResult ProbeDirectory(string root, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(root)) return DumpStructureProbeResult.Invalid("Dump directory no longer exists.");
        cancellationToken.ThrowIfCancellationRequested();
        var json = Path.Combine(root, "json");
        if (!File.Exists(Path.Combine(json, "globals.json")))
        {
            return DumpStructureProbeResult.Invalid("Required document 'json/globals.json' is missing.");
        }

        foreach (var category in new[] { "classes", "enums", "bitfields" })
        {
            cancellationToken.ThrowIfCancellationRequested();
            var categoryPath = Path.Combine(json, category);
            if (!Directory.Exists(categoryPath) || !Directory.EnumerateFiles(categoryPath, "*.json", SearchOption.TopDirectoryOnly).Any())
            {
                return DumpStructureProbeResult.Invalid($"Required RTTI documents under 'json/{category}/' are missing.");
            }
        }
        return DumpStructureProbeResult.Valid;
    }

    private static DumpStructureProbeResult ProbeZip(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path)) return DumpStructureProbeResult.Invalid("ZIP archive no longer exists.");
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
        if (archive.Entries.Count > DumpReadLimits.Default.MaxArchiveEntries)
        {
            return DumpStructureProbeResult.Invalid("Archive contains too many entries.");
        }

        var entries = new List<(string Path, bool IsDirectory)>(archive.Entries.Count);
        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var isDirectory = entry.FullName.EndsWith("/", StringComparison.Ordinal) || entry.FullName.EndsWith('\\');
            entries.Add((DumpPath.NormalizeAndValidate(
                entry.FullName, isDirectory, DumpReadLimits.Default.MaxLogicalPathLength), isDirectory));
        }
        DumpPath.ValidateNoCollisions(entries);

        var files = entries.Where(entry => !entry.IsDirectory).Select(entry => entry.Path).ToHashSet(StringComparer.Ordinal);
        if (!files.Contains("json/globals.json"))
        {
            return DumpStructureProbeResult.Invalid("Required document 'json/globals.json' is missing.");
        }
        foreach (var category in new[] { "classes", "enums", "bitfields" })
        {
            var prefix = $"json/{category}/";
            if (!files.Any(file => file.StartsWith(prefix, StringComparison.Ordinal) &&
                file.EndsWith(".json", StringComparison.Ordinal) && file.Length > prefix.Length + ".json".Length))
            {
                return DumpStructureProbeResult.Invalid($"Required RTTI documents under '{prefix}' are missing.");
            }
        }
        return DumpStructureProbeResult.Valid;
    }
}
