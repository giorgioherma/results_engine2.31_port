namespace RttiDiffAnalyzer.Navigation;

/// <summary>Strength of textual evidence, never a claim about runtime effects.</summary>
public enum DomainConfidence
{
    High,
    Medium,
    Low,
}

public sealed record DomainAnnotation(
    string DomainId,
    DomainConfidence Confidence,
    string RuleId,
    IReadOnlyList<string> Evidence);
