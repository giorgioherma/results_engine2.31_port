using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Classification;

public static class CompatibilityClassifier
{
    public static IReadOnlyList<ClassifiedChange> Classify(IReadOnlyList<RawChange> changes)
    {
        ArgumentNullException.ThrowIfNull(changes);
        return changes.Select(ClassifyOne).ToArray();
    }

    private static ClassifiedChange ClassifyOne(RawChange change)
    {
        var rule = CompatibilityRules.Ordered.First(item => item.Matches(change));
        return new(
            change.Id,
            change.EntityPath,
            change.EntityKind,
            change.ChangeKind,
            rule.Severity,
            rule.Confidence,
            rule.Code,
            rule.Rationale,
            change.Deltas,
            change.RelatedCandidates);
    }
}
