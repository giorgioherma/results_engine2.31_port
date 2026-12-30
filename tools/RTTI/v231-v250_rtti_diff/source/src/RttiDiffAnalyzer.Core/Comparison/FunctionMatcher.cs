using System.Globalization;
using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Comparison;

public sealed record FunctionPair(RttiFunction OldFunction, RttiFunction NewFunction);

public sealed record FunctionMatchResult(
    IReadOnlyList<FunctionPair> ExactMatches,
    IReadOnlyList<RawChange> Changes);

public static class FunctionMatcher
{
    public static FunctionMatchResult Match(
        string? owner,
        IReadOnlyList<RttiFunction> oldFunctions,
        IReadOnlyList<RttiFunction> newFunctions)
    {
        var oldItems = oldFunctions.Select((function, index) => new Item(index, function, CanonicalSignature.Create(owner, function))).ToArray();
        var newItems = newFunctions.Select((function, index) => new Item(index, function, CanonicalSignature.Create(owner, function))).ToArray();
        var consumedOld = new HashSet<int>();
        var consumedNew = new HashSet<int>();
        var exactPairs = new List<FunctionPair>();
        var changes = new List<RawChange>();
        var sharedSignatures = oldItems.Select(item => item.Signature)
            .Intersect(newItems.Select(item => item.Signature), StringComparer.Ordinal)
            .OrderBy(item => item, StringComparer.Ordinal)
            .ToArray();

        foreach (var signature in sharedSignatures)
        {
            foreach (var oldItem in oldItems.Where(item =>
                         item.Signature == signature && !consumedOld.Contains(item.Index)))
            {
                var newItem = newItems.FirstOrDefault(item =>
                    item.Signature == signature &&
                    !consumedNew.Contains(item.Index) &&
                    AreFunctionsIdentical(oldItem.Function, item.Function));
                if (newItem is null)
                {
                    continue;
                }

                consumedOld.Add(oldItem.Index);
                consumedNew.Add(newItem.Index);
                exactPairs.Add(new(oldItem.Function, newItem.Function));
            }
        }

        foreach (var signature in sharedSignatures)
        {
            var oldMatches = oldItems.Where(item => item.Signature == signature && !consumedOld.Contains(item.Index)).ToArray();
            var newMatches = newItems.Where(item => item.Signature == signature && !consumedNew.Contains(item.Index)).ToArray();
            if (oldMatches.Length != 1 || newMatches.Length != 1)
            {
                continue;
            }

            consumedOld.Add(oldMatches[0].Index);
            consumedNew.Add(newMatches[0].Index);
            exactPairs.Add(new(oldMatches[0].Function, newMatches[0].Function));
            var metadata = CompareFunctions(owner, oldMatches[0], newMatches[0], includeSignature: false);
            if (metadata is not null)
            {
                changes.Add(metadata);
            }
        }

        var unmatchedOld = oldItems.Where(item => !consumedOld.Contains(item.Index)).ToArray();
        var unmatchedNew = newItems.Where(item => !consumedNew.Contains(item.Index)).ToArray();
        var names = unmatchedOld.Select(item => item.Function.ShortName)
            .Concat(unmatchedNew.Select(item => item.Function.ShortName))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(item => item, StringComparer.Ordinal);

        foreach (var name in names)
        {
            var oldGroup = unmatchedOld.Where(item => item.Function.ShortName == name).OrderBy(item => item.Signature, StringComparer.Ordinal).ToArray();
            var newGroup = unmatchedNew.Where(item => item.Function.ShortName == name).OrderBy(item => item.Signature, StringComparer.Ordinal).ToArray();
            if (oldGroup.Length == 1 && newGroup.Length == 1)
            {
                changes.Add(CompareFunctions(owner, oldGroup[0], newGroup[0], includeSignature: true)!);
                continue;
            }

            var oldCandidates = oldGroup.Select(item => item.Signature).OrderBy(item => item, StringComparer.Ordinal).ToArray();
            var newCandidates = newGroup.Select(item => item.Signature).OrderBy(item => item, StringComparer.Ordinal).ToArray();
            for (var index = 0; index < oldGroup.Length; index++)
            {
                changes.Add(Create(
                    owner,
                    oldGroup[index],
                    ChangeKind.Removed,
                    [],
                    newCandidates,
                    oldGroup.Length > 1 ? index : null));
            }

            for (var index = 0; index < newGroup.Length; index++)
            {
                changes.Add(Create(
                    owner,
                    newGroup[index],
                    ChangeKind.Added,
                    [],
                    oldCandidates,
                    newGroup.Length > 1 ? index : null));
            }
        }

        return new(
            exactPairs,
            changes.OrderBy(change => change.EntityPath, StringComparer.Ordinal).ThenBy(change => change.ChangeKind).ToArray());
    }

    private static bool AreFunctionsIdentical(RttiFunction left, RttiFunction right)
    {
        if (!string.Equals(left.ShortName, right.ShortName, StringComparison.Ordinal) ||
            !string.Equals(left.FullName, right.FullName, StringComparison.Ordinal) ||
            left.Flags != right.Flags ||
            left.Index != right.Index ||
            left.Parameters.Count != right.Parameters.Count)
        {
            return false;
        }

        if (left.Return is null || right.Return is null)
        {
            if (left.Return is not null || right.Return is not null)
            {
                return false;
            }
        }
        else if (!string.Equals(left.Return.Type, right.Return.Type, StringComparison.Ordinal) ||
                 left.Return.Flags != right.Return.Flags)
        {
            return false;
        }

        for (var index = 0; index < left.Parameters.Count; index++)
        {
            var leftParameter = left.Parameters[index];
            var rightParameter = right.Parameters[index];
            if (!string.Equals(leftParameter.Name, rightParameter.Name, StringComparison.Ordinal) ||
                !string.Equals(leftParameter.Type, rightParameter.Type, StringComparison.Ordinal) ||
                leftParameter.Flags != rightParameter.Flags)
            {
                return false;
            }
        }

        return true;
    }

    private static RawChange? CompareFunctions(string? owner, Item oldItem, Item newItem, bool includeSignature)
    {
        var deltas = new List<FieldDelta>();
        if (includeSignature)
        {
            AddDelta(deltas, "signature", oldItem.Signature, newItem.Signature);
        }

        AddDelta(deltas, "flags", Format(oldItem.Function.Flags), Format(newItem.Function.Flags));
        AddDelta(deltas, "fullName", oldItem.Function.FullName, newItem.Function.FullName);
        AddDelta(deltas, "index", Format(oldItem.Function.Index), Format(newItem.Function.Index));
        AddDelta(deltas, "parameters.count", Format(oldItem.Function.Parameters.Count), Format(newItem.Function.Parameters.Count));

        var sharedParameters = Math.Min(oldItem.Function.Parameters.Count, newItem.Function.Parameters.Count);
        for (var index = 0; index < sharedParameters; index++)
        {
            var oldParameter = oldItem.Function.Parameters[index];
            var newParameter = newItem.Function.Parameters[index];
            AddDelta(deltas, $"parameter[{index}].flags", Format(oldParameter.Flags), Format(newParameter.Flags));
            AddDelta(deltas, $"parameter[{index}].name", oldParameter.Name, newParameter.Name);
            AddDelta(deltas, $"parameter[{index}].type", oldParameter.Type, newParameter.Type);
        }

        AddDelta(deltas, "return.flags", Format(oldItem.Function.Return?.Flags), Format(newItem.Function.Return?.Flags));
        AddDelta(deltas, "return.type", oldItem.Function.Return?.Type, newItem.Function.Return?.Type);
        var ordered = deltas.OrderBy(delta => delta.Field, StringComparer.Ordinal).ToArray();
        return ordered.Length == 0 ? null : Create(owner, oldItem, ChangeKind.Modified, ordered, []);
    }

    private static RawChange Create(
        string? owner,
        Item item,
        ChangeKind changeKind,
        IReadOnlyList<FieldDelta> deltas,
        IReadOnlyList<string> relatedCandidates,
        int? occurrence = null)
    {
        var kind = owner is null ? RttiEntityKind.GlobalFunction : RttiEntityKind.Function;
        var path = owner is null ? $"global:{item.Signature}" : $"class:{owner}/function:{item.Signature}";
        var identityPath = occurrence is null ? path : $"{path}\noccurrence:{occurrence.Value}";
        return new(RawChange.CreateId(kind, identityPath, changeKind), path, kind, changeKind, deltas, relatedCandidates);
    }

    private static void AddDelta(ICollection<FieldDelta> deltas, string field, string? oldValue, string? newValue)
    {
        if (!string.Equals(oldValue, newValue, StringComparison.Ordinal))
        {
            deltas.Add(new(field, oldValue, newValue));
        }
    }

    private static string Format(ulong value) => value.ToString(CultureInfo.InvariantCulture);

    private static string? Format(ulong? value) => value?.ToString(CultureInfo.InvariantCulture);

    private static string? Format(int? value) => value?.ToString(CultureInfo.InvariantCulture);

    private static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);

    private sealed record Item(int Index, RttiFunction Function, string Signature);
}
