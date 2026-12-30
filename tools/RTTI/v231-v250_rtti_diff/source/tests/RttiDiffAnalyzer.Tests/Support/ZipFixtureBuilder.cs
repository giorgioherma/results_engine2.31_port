using System.IO.Compression;
using System.Text;

namespace RttiDiffAnalyzer.Tests.Support;

internal static class ZipFixtureBuilder
{
    public static string Create(string directory, params (string Path, string Content)[] entries)
    {
        var path = Path.Combine(directory, $"fixture-{Guid.NewGuid():N}.zip");
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (entryPath, content) in entries)
        {
            var entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
            using var stream = entry.Open();
            var bytes = Encoding.UTF8.GetBytes(content);
            stream.Write(bytes);
        }

        return path;
    }
}
