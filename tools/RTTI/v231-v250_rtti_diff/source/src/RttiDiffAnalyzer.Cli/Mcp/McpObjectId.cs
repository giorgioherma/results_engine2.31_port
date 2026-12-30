using System.Security.Cryptography;
using System.Text;

namespace RttiDiffAnalyzer.Cli.Mcp;

public static class McpObjectId
{
    public static string Create(string kind, string fingerprint)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprint);
        var normalizedKind = kind.Trim().ToLowerInvariant();
        if (normalizedKind.Any(character => character is < 'a' or > 'z'))
            throw new ArgumentException("MCP object ID kinds may contain lowercase ASCII letters only.", nameof(kind));
        var material = Encoding.UTF8.GetBytes($"{normalizedKind}\0{fingerprint.Trim().ToUpperInvariant()}");
        var digest = SHA256.HashData(material);
        return $"{normalizedKind}_{Convert.ToHexString(digest.AsSpan(0, 20)).ToLowerInvariant()}";
    }
}
