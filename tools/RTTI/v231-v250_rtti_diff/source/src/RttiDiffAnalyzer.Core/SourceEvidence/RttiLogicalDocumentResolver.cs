using RttiDiffAnalyzer.Input;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.SourceEvidence;

public static class RttiLogicalDocumentResolver
{
    public static string? Resolve(ClassifiedChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var logicalPath = change.EntityKind switch
        {
            RttiEntityKind.Class => ResolveTopLevel(change.EntityPath, "class:", "json/classes"),
            RttiEntityKind.Property => ResolveMember(change.EntityPath, "class:", "/property:", "json/classes"),
            RttiEntityKind.Function => ResolveMember(change.EntityPath, "class:", "/function:", "json/classes"),
            RttiEntityKind.Enum => ResolveTopLevel(change.EntityPath, "enum:", "json/enums"),
            RttiEntityKind.EnumMember => ResolveMember(change.EntityPath, "enum:", "/member:", "json/enums"),
            RttiEntityKind.Bitfield => ResolveTopLevel(change.EntityPath, "bitfield:", "json/bitfields"),
            RttiEntityKind.BitfieldMember => ResolveMember(change.EntityPath, "bitfield:", "/member:", "json/bitfields"),
            RttiEntityKind.GlobalFunction => ResolveGlobal(change.EntityPath),
            _ => null,
        };

        if (logicalPath is null)
        {
            return null;
        }

        try
        {
            var normalized = DumpPath.NormalizeAndValidate(logicalPath, isDirectory: false, DumpReadLimits.Default.MaxLogicalPathLength);
            return DumpPath.IsSupportedDocument(normalized) ? normalized : null;
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    private static string? ResolveTopLevel(string entityPath, string prefix, string root)
    {
        if (!entityPath.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var name = entityPath[prefix.Length..];
        return IsSingleNonEmptySegment(name) ? $"{root}/{name}.json" : null;
    }

    private static string? ResolveMember(string entityPath, string prefix, string marker, string root)
    {
        if (!entityPath.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var markerIndex = entityPath.IndexOf(marker, prefix.Length, StringComparison.Ordinal);
        if (markerIndex < 0 || entityPath.IndexOf('/', markerIndex + marker.Length) >= 0)
        {
            return null;
        }

        var owner = entityPath[prefix.Length..markerIndex];
        var member = entityPath[(markerIndex + marker.Length)..];
        return IsSingleNonEmptySegment(owner) && IsSingleNonEmptySegment(member)
            ? $"{root}/{owner}.json"
            : null;
    }

    private static string? ResolveGlobal(string entityPath)
    {
        const string prefix = "global:";
        return entityPath.StartsWith(prefix, StringComparison.Ordinal) &&
               IsSingleNonEmptySegment(entityPath[prefix.Length..])
            ? "json/globals.json"
            : null;
    }

    private static bool IsSingleNonEmptySegment(string value) =>
        value.Length > 0 && !value.Contains('/', StringComparison.Ordinal);
}
