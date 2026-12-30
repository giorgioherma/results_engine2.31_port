using RttiDiffAnalyzer.Model;

namespace RttiDiffAnalyzer.Navigation;

/// <summary>Classifies deterministic textual evidence without opening files or inferring behavior.</summary>
public static class DomainClassifier
{
    private const int MaximumEvidenceCount = 8;
    private const int MaximumEvidenceLength = 256;

    public static IReadOnlyList<DomainAnnotation> Classify(ClassifiedChange change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var sources = EvidenceSources(change)
            .OrderBy(item => item.Confidence)
            .ThenBy(item => item.Label, StringComparer.Ordinal)
            .ThenBy(item => item.Value, StringComparer.Ordinal)
            .ToArray();
        var annotations = new List<DomainAnnotation>();
        foreach (var rule in DomainRulePack.Rules)
        {
            var confidence = DomainConfidence.Low;
            var evidence = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var source in sources)
            {
                foreach (var token in IdentifierTokens(source.Value))
                {
                    if (!rule.Tokens.Contains(token, StringComparer.OrdinalIgnoreCase)) continue;
                    if (source.Confidence < confidence) confidence = source.Confidence;
                    var text = Bound($"{source.Label} contains identifier token '{token.ToLowerInvariant()}'.");
                    if (evidence.Count < MaximumEvidenceCount && seen.Add(text)) evidence.Add(text);
                }
            }

            if (evidence.Count > 0)
                annotations.Add(new(rule.DomainId, confidence, rule.RuleId, evidence.AsReadOnly()));
        }

        if (annotations.Count == 0)
            annotations.Add(new("Unknown", DomainConfidence.Low, "DOMAIN_NO_RULE_MATCH",
                Array.AsReadOnly(new[] { "No rule matched the available entity, referenced-type, or document-path text." })));
        return annotations.OrderBy(item => item.DomainId, StringComparer.Ordinal).ToList().AsReadOnly();
    }

    private static IEnumerable<EvidenceSource> EvidenceSources(ClassifiedChange change)
    {
        yield return new("entityPath", change.EntityPath, DomainConfidence.High);
        foreach (var delta in change.Deltas)
        {
            var confidence = delta.Field == "documentPath" ? DomainConfidence.Low : DomainConfidence.Medium;
            if (delta.Field != "documentPath" && !IsTypeField(delta.Field)) continue;
            if (delta.OldValue is not null) yield return new(delta.Field + ".old", delta.OldValue, confidence);
            if (delta.NewValue is not null) yield return new(delta.Field + ".new", delta.NewValue, confidence);
        }
    }

    private static bool IsTypeField(string field)
    {
        if (field is "type" or "parent" or "return.type" or "signature") return true;
        const string prefix = "parameter[";
        const string suffix = "].type";
        return field.Length > prefix.Length + suffix.Length &&
            field.StartsWith(prefix, StringComparison.Ordinal) &&
            field.EndsWith(suffix, StringComparison.Ordinal) &&
            field.AsSpan(prefix.Length, field.Length - prefix.Length - suffix.Length).IndexOfAnyExceptInRange('0', '9') < 0;
    }

    // Split punctuation, camelCase and acronym boundaries. In particular "UIWidget"
    // matches UI, while "Guid" and "Multiplayer" do not match incidental substrings.
    private static IEnumerable<string> IdentifierTokens(string text)
    {
        var start = 0;
        for (var index = 0; index <= text.Length; index++)
        {
            var delimiter = index == text.Length || !char.IsAsciiLetterOrDigit(text[index]);
            var boundary = !delimiter && index > start && char.IsAsciiLetterUpper(text[index]) &&
                (char.IsAsciiLetterLower(text[index - 1]) || char.IsAsciiDigit(text[index - 1]) ||
                 (char.IsAsciiLetterUpper(text[index - 1]) && index + 1 < text.Length && char.IsAsciiLetterLower(text[index + 1])));
            if (!delimiter && !boundary) continue;
            if (index > start) yield return text[start..index];
            start = delimiter ? index + 1 : index;
        }
    }

    private static string Bound(string value) =>
        value.Length <= MaximumEvidenceLength ? value : value[..(MaximumEvidenceLength - 3)] + "...";

    private sealed record EvidenceSource(string Label, string Value, DomainConfidence Confidence);
}
