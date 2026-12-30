using System.Globalization;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Comparison;

public static class SnapshotComparer
{
    public static IReadOnlyList<RawChange> Compare(RttiSnapshot oldSnapshot, RttiSnapshot newSnapshot)
    {
        var changes = new List<RawChange>(CompareStructural(oldSnapshot, newSnapshot));
        foreach (var className in oldSnapshot.Classes.Keys.Intersect(newSnapshot.Classes.Keys, StringComparer.Ordinal))
        {
            changes.AddRange(FunctionMatcher.Match(
                className,
                oldSnapshot.Classes[className].Functions,
                newSnapshot.Classes[className].Functions).Changes);
        }

        changes.AddRange(FunctionMatcher.Match(null, oldSnapshot.GlobalFunctions, newSnapshot.GlobalFunctions).Changes);
        return changes
            .OrderBy(change => change.EntityPath, StringComparer.Ordinal)
            .ThenBy(change => change.ChangeKind)
            .ToArray();
    }

    public static IReadOnlyList<RawChange> CompareStructural(RttiSnapshot oldSnapshot, RttiSnapshot newSnapshot)
    {
        ArgumentNullException.ThrowIfNull(oldSnapshot);
        ArgumentNullException.ThrowIfNull(newSnapshot);

        var changes = new List<RawChange>();
        CompareClasses(oldSnapshot.Classes, newSnapshot.Classes, changes);

        var transitionedOldEnums = oldSnapshot.Enums.Keys
            .Where(name => !newSnapshot.Enums.ContainsKey(name) && !oldSnapshot.Bitfields.ContainsKey(name) && newSnapshot.Bitfields.ContainsKey(name))
            .ToHashSet(StringComparer.Ordinal);
        var transitionedOldBitfields = oldSnapshot.Bitfields.Keys
            .Where(name => !newSnapshot.Bitfields.ContainsKey(name) && !oldSnapshot.Enums.ContainsKey(name) && newSnapshot.Enums.ContainsKey(name))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var name in transitionedOldEnums)
        {
            changes.Add(Create(
                RttiEntityKind.Enum,
                $"enum:{name}",
                ChangeKind.Modified,
                [new("category", "Enum", "Bitfield")]));
        }

        foreach (var name in transitionedOldBitfields)
        {
            changes.Add(Create(
                RttiEntityKind.Bitfield,
                $"bitfield:{name}",
                ChangeKind.Modified,
                [new("category", "Bitfield", "Enum")]));
        }

        CompareNamedTypes(
            oldSnapshot.Enums,
            newSnapshot.Enums,
            transitionedOldEnums,
            transitionedOldBitfields,
            RttiEntityKind.Enum,
            RttiEntityKind.EnumMember,
            "enum",
            changes);
        CompareNamedTypes(
            oldSnapshot.Bitfields,
            newSnapshot.Bitfields,
            transitionedOldBitfields,
            transitionedOldEnums,
            RttiEntityKind.Bitfield,
            RttiEntityKind.BitfieldMember,
            "bitfield",
            changes);

        return changes
            .OrderBy(change => change.EntityPath, StringComparer.Ordinal)
            .ThenBy(change => change.ChangeKind)
            .ToArray();
    }

    private static void CompareClasses(
        IReadOnlyDictionary<string, RttiClass> oldClasses,
        IReadOnlyDictionary<string, RttiClass> newClasses,
        ICollection<RawChange> changes)
    {
        foreach (var name in oldClasses.Keys.Except(newClasses.Keys, StringComparer.Ordinal))
        {
            changes.Add(Create(RttiEntityKind.Class, $"class:{name}", ChangeKind.Removed));
        }

        foreach (var name in newClasses.Keys.Except(oldClasses.Keys, StringComparer.Ordinal))
        {
            changes.Add(Create(RttiEntityKind.Class, $"class:{name}", ChangeKind.Added));
        }

        foreach (var name in oldClasses.Keys.Intersect(newClasses.Keys, StringComparer.Ordinal))
        {
            var oldClass = oldClasses[name];
            var newClass = newClasses[name];
            var deltas = new List<FieldDelta>();
            AddDelta(deltas, "flags", Format(oldClass.Flags), Format(newClass.Flags));
            AddDelta(deltas, "parent", oldClass.Parent, newClass.Parent);
            AddModified(changes, RttiEntityKind.Class, $"class:{name}", deltas);
            CompareProperties(oldClass, newClass, changes);
        }
    }

    private static void CompareProperties(RttiClass oldClass, RttiClass newClass, ICollection<RawChange> changes)
    {
        var oldProperties = oldClass.Properties.ToDictionary(property => property.Name, StringComparer.Ordinal);
        var newProperties = newClass.Properties.ToDictionary(property => property.Name, StringComparer.Ordinal);

        foreach (var name in oldProperties.Keys.Except(newProperties.Keys, StringComparer.Ordinal))
        {
            changes.Add(Create(RttiEntityKind.Property, $"class:{oldClass.Name}/property:{name}", ChangeKind.Removed));
        }

        foreach (var name in newProperties.Keys.Except(oldProperties.Keys, StringComparer.Ordinal))
        {
            changes.Add(Create(RttiEntityKind.Property, $"class:{oldClass.Name}/property:{name}", ChangeKind.Added));
        }

        foreach (var name in oldProperties.Keys.Intersect(newProperties.Keys, StringComparer.Ordinal))
        {
            var oldProperty = oldProperties[name];
            var newProperty = newProperties[name];
            var deltas = new List<FieldDelta>();
            AddDelta(deltas, "flags", Format(oldProperty.Flags), Format(newProperty.Flags));
            AddDelta(deltas, "group", oldProperty.Group, newProperty.Group);
            AddDelta(deltas, "type", oldProperty.Type, newProperty.Type);
            AddModified(changes, RttiEntityKind.Property, $"class:{oldClass.Name}/property:{name}", deltas);
        }
    }

    private static void CompareNamedTypes<T>(
        IReadOnlyDictionary<string, T> oldTypes,
        IReadOnlyDictionary<string, T> newTypes,
        IReadOnlySet<string> transitionedFromThis,
        IReadOnlySet<string> transitionedToThis,
        RttiEntityKind typeKind,
        RttiEntityKind memberKind,
        string pathPrefix,
        ICollection<RawChange> changes)
        where T : notnull
    {
        foreach (var name in oldTypes.Keys.Except(newTypes.Keys, StringComparer.Ordinal).Except(transitionedFromThis, StringComparer.Ordinal))
        {
            changes.Add(Create(typeKind, $"{pathPrefix}:{name}", ChangeKind.Removed));
        }

        foreach (var name in newTypes.Keys.Except(oldTypes.Keys, StringComparer.Ordinal).Except(transitionedToThis, StringComparer.Ordinal))
        {
            changes.Add(Create(typeKind, $"{pathPrefix}:{name}", ChangeKind.Added));
        }

        foreach (var name in oldTypes.Keys.Intersect(newTypes.Keys, StringComparer.Ordinal))
        {
            var oldMembers = GroupMemberValues(GetMembers(oldTypes[name]));
            var newMembers = GroupMemberValues(GetMembers(newTypes[name]));
            foreach (var memberName in oldMembers.Keys.Except(newMembers.Keys, StringComparer.Ordinal))
            {
                changes.Add(Create(memberKind, $"{pathPrefix}:{name}/member:{memberName}", ChangeKind.Removed));
            }

            foreach (var memberName in newMembers.Keys.Except(oldMembers.Keys, StringComparer.Ordinal))
            {
                changes.Add(Create(memberKind, $"{pathPrefix}:{name}/member:{memberName}", ChangeKind.Added));
            }

            foreach (var memberName in oldMembers.Keys.Intersect(newMembers.Keys, StringComparer.Ordinal))
            {
                var deltas = new List<FieldDelta>();
                AddDelta(deltas, "value", FormatValues(oldMembers[memberName]), FormatValues(newMembers[memberName]));
                AddModified(changes, memberKind, $"{pathPrefix}:{name}/member:{memberName}", deltas);
            }
        }
    }

    private static IReadOnlyDictionary<string, long[]> GroupMemberValues(IEnumerable<RttiNamedValue> members) =>
        members
            .GroupBy(member => member.Name, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.Select(member => member.Value).OrderBy(value => value).ToArray(),
                StringComparer.Ordinal);

    private static string FormatValues(IReadOnlyList<long> values) =>
        values.Count == 1
            ? Format(values[0])
            : $"[{string.Join(", ", values.Select(Format))}]";

    private static IReadOnlyList<RttiNamedValue> GetMembers<T>(T value) => value switch
    {
        RttiEnum enumeration => enumeration.Members,
        RttiBitfield bitfield => bitfield.Members,
        _ => throw new InvalidOperationException($"Unsupported named type: {typeof(T).Name}"),
    };

    private static void AddDelta(ICollection<FieldDelta> deltas, string field, string? oldValue, string? newValue)
    {
        if (!string.Equals(oldValue, newValue, StringComparison.Ordinal))
        {
            deltas.Add(new(field, oldValue, newValue));
        }
    }

    private static void AddModified(
        ICollection<RawChange> changes,
        RttiEntityKind kind,
        string path,
        IEnumerable<FieldDelta> deltas)
    {
        var ordered = deltas.OrderBy(delta => delta.Field, StringComparer.Ordinal).ToArray();
        if (ordered.Length > 0)
        {
            changes.Add(Create(kind, path, ChangeKind.Modified, ordered));
        }
    }

    private static RawChange Create(
        RttiEntityKind kind,
        string path,
        ChangeKind changeKind,
        IReadOnlyList<FieldDelta>? deltas = null) =>
        new(RawChange.CreateId(kind, path, changeKind), path, kind, changeKind, deltas ?? [], []);

    private static string Format(ulong value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Format(long value) => value.ToString(CultureInfo.InvariantCulture);
}
