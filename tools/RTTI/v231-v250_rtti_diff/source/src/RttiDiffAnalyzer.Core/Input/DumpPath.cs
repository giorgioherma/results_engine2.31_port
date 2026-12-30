namespace RttiDiffAnalyzer.Input;

public static class DumpPath
{
    public static string NormalizeAndValidate(string path, bool isDirectory, int maxLength)
    {
        if (string.IsNullOrEmpty(path))
        {
            throw new InvalidDataException("Dump entry path is empty.");
        }

        var normalized = path.Replace('\\', '/');
        if (isDirectory && normalized.EndsWith("/", StringComparison.Ordinal))
        {
            normalized = normalized[..^1];
        }

        if (normalized.Length == 0 || normalized.Length > maxLength || normalized.StartsWith("/", StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Unsafe dump entry path: {path}");
        }

        var segments = normalized.Split('/');
        if (segments.Any(segment =>
                segment.Length == 0 ||
                segment is "." or ".." ||
                segment.Contains(':', StringComparison.Ordinal)))
        {
            throw new InvalidDataException($"Unsafe dump entry path: {path}");
        }

        return normalized;
    }

    public static bool IsSupportedDocument(string logicalPath)
    {
        if (string.Equals(logicalPath, "json/globals.json", StringComparison.Ordinal))
        {
            return true;
        }

        var parts = logicalPath.Split('/');
        return parts.Length == 3 &&
               string.Equals(parts[0], "json", StringComparison.Ordinal) &&
               (string.Equals(parts[1], "classes", StringComparison.Ordinal) ||
                string.Equals(parts[1], "enums", StringComparison.Ordinal) ||
                string.Equals(parts[1], "bitfields", StringComparison.Ordinal)) &&
               parts[2].EndsWith(".json", StringComparison.Ordinal) &&
               parts[2].Length > ".json".Length;
    }

    public static void ValidateNoCollisions(IEnumerable<(string Path, bool IsDirectory)> entries)
    {
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var (path, isDirectory) in entries)
        {
            var target = isDirectory ? directories : files;
            if (!target.Add(path) || (!isDirectory && directories.Contains(path)) || (isDirectory && files.Contains(path)))
            {
                throw new InvalidDataException($"Duplicate or colliding dump entry: {path}");
            }

            var segments = path.Split('/');
            var prefix = string.Empty;
            for (var index = 0; index < segments.Length - 1; index++)
            {
                prefix = index == 0 ? segments[index] : $"{prefix}/{segments[index]}";
                if (files.Contains(prefix))
                {
                    throw new InvalidDataException($"File/directory collision at: {prefix}");
                }

                directories.Add(prefix);
            }

            if (!isDirectory && directories.Any(directory => directory.StartsWith($"{path}/", StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidDataException($"File/directory collision at: {path}");
            }
        }
    }
}
