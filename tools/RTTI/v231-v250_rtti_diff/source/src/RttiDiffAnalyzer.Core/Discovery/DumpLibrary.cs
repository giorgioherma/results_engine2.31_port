using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Discovery;

public static class DumpLibrary
{
    public static async Task<IReadOnlyList<DumpCandidate>> ScanAsync(
        string dumpsRoot,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dumpsRoot);
        cancellationToken.ThrowIfCancellationRequested();
        var root = Path.GetFullPath(dumpsRoot);
        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException($"Managed dumps folder does not exist: {root}");
        }

        var candidates = new List<DumpCandidate>();
        foreach (var entry in Directory.EnumerateFileSystemEntries(root))
        {
            cancellationToken.ThrowIfCancellationRequested();
            candidates.AddRange(await ScanEntryAsync(root, entry, cancellationToken).ConfigureAwait(false));
        }

        var ordered = candidates
            .OrderBy(candidate => candidate.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(candidate => candidate.Path, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var fingerprints = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < ordered.Length; index++)
        {
            var candidate = ordered[index];
            if (candidate.State != DumpCandidateState.Valid || candidate.ContentFingerprint is null) continue;
            if (fingerprints.Add(candidate.ContentFingerprint)) continue;
            ordered[index] = candidate with
            {
                State = DumpCandidateState.Duplicate,
                Diagnostic = "Duplicate verified dump content; it is not counted as a separate comparison source.",
            };
        }
        return ordered;
    }

    private static async Task<IReadOnlyList<DumpCandidate>> ScanEntryAsync(
        string root,
        string entry,
        CancellationToken cancellationToken)
    {
        var found = new List<DumpCandidate>();
        var fullPath = Path.GetFullPath(entry);
        if (!IsWithinRoot(fullPath, root)) return found;
        try
        {
            var attributes = File.GetAttributes(fullPath);
            if ((attributes & FileAttributes.Directory) == 0)
            {
                if (string.Equals(Path.GetExtension(fullPath), ".zip", StringComparison.OrdinalIgnoreCase))
                {
                    found.Add(await ProbeCandidateAsync(fullPath, DumpSourceKind.Zip, 0, cancellationToken).ConfigureAwait(false));
                }
                return found;
            }

            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                found.Add(InvalidDirectory(fullPath, 0, "Reparse-point directories are not scanned."));
                return found;
            }

            var direct = await ProbeCandidateAsync(fullPath, DumpSourceKind.Directory, 0, cancellationToken).ConfigureAwait(false);
            found.Add(direct);
            if (direct.State == DumpCandidateState.Valid) return found;

            foreach (var child in Directory.EnumerateFileSystemEntries(fullPath))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var childPath = Path.GetFullPath(child);
                if (!IsWithinRoot(childPath, root)) continue;
                var childAttributes = File.GetAttributes(childPath);
                if ((childAttributes & FileAttributes.Directory) == 0)
                {
                    if (string.Equals(Path.GetExtension(childPath), ".zip", StringComparison.OrdinalIgnoreCase))
                    {
                        found.Add(await ProbeCandidateAsync(
                            childPath, DumpSourceKind.Zip, 1, cancellationToken).ConfigureAwait(false));
                    }
                    continue;
                }
                if ((childAttributes & FileAttributes.ReparsePoint) != 0)
                {
                    found.Add(InvalidDirectory(childPath, 1, "Reparse-point directories are not scanned."));
                    continue;
                }
                found.Add(await ProbeCandidateAsync(
                    childPath, DumpSourceKind.Directory, 1, cancellationToken).ConfigureAwait(false));
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            var kind = string.Equals(Path.GetExtension(fullPath), ".zip", StringComparison.OrdinalIgnoreCase)
                ? DumpSourceKind.Zip
                : DumpSourceKind.Directory;
            var directIndex = found.FindIndex(candidate =>
                candidate.DiscoveryDepth == 0 && string.Equals(candidate.Path, fullPath, StringComparison.OrdinalIgnoreCase));
            var failure = new DumpCandidate(
                fullPath, DisplayName(fullPath), kind, 0, DumpCandidateState.Invalid, exception.Message);
            if (directIndex >= 0) found[directIndex] = failure;
            else found.Add(failure);
        }
        return found;
    }

    private static async Task<DumpCandidate> ProbeCandidateAsync(
        string path,
        DumpSourceKind sourceKind,
        int depth,
        CancellationToken cancellationToken)
    {
        var probe = await DumpStructureProbe.ProbeAsync(path, sourceKind, cancellationToken).ConfigureAwait(false);
        var fingerprint = probe.State == DumpCandidateState.Valid
            ? await ComputeFingerprintAsync(path, sourceKind, cancellationToken).ConfigureAwait(false)
            : null;
        return new(path, DisplayName(path), sourceKind, depth, probe.State, probe.Diagnostic, fingerprint);
    }

    private static async Task<string> ComputeFingerprintAsync(
        string path,
        DumpSourceKind sourceKind,
        CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        if (sourceKind == DumpSourceKind.Zip)
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
                81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
            foreach (var entry in archive.Entries
                         .Where(entry => !string.IsNullOrEmpty(entry.Name))
                         .OrderBy(entry => entry.FullName, StringComparer.OrdinalIgnoreCase))
            {
                AppendName(hash, entry.FullName);
                await using var content = entry.Open();
                await AppendContentAsync(hash, content, cancellationToken).ConfigureAwait(false);
            }
        }
        else
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = false,
                AttributesToSkip = FileAttributes.ReparsePoint,
            };
            foreach (var file in Directory.EnumerateFiles(path, "*", options)
                         .OrderBy(file => Path.GetRelativePath(path, file), StringComparer.OrdinalIgnoreCase))
            {
                AppendName(hash, Path.GetRelativePath(path, file).Replace(Path.DirectorySeparatorChar, '/'));
                await using var content = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read,
                    81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
                await AppendContentAsync(hash, content, cancellationToken).ConfigureAwait(false);
            }
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static void AppendName(IncrementalHash hash, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value.Replace('\\', '/').ToUpperInvariant());
        hash.AppendData(BitConverter.GetBytes(bytes.Length));
        hash.AppendData(bytes);
    }

    private static async Task AppendContentAsync(
        IncrementalHash hash,
        Stream stream,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false)) > 0)
            hash.AppendData(buffer, 0, read);
    }

    private static DumpCandidate InvalidDirectory(string path, int depth, string diagnostic) =>
        new(path, DisplayName(path), DumpSourceKind.Directory, depth, DumpCandidateState.Invalid, diagnostic);

    private static string DisplayName(string path) => Path.GetFileName(Path.TrimEndingDirectorySeparator(path));

    private static bool IsWithinRoot(string candidate, string root)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var prefix = Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar;
        return candidate.StartsWith(prefix, comparison);
    }
}
