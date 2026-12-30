namespace RttiDiffAnalyzer.Navigation;

/// <summary>
/// Versioned identifier-token rules. Tokens describe dump text, not runtime behavior.
/// Updating these rules does not change the canonical report or navigation schema.
/// </summary>
public static class DomainRulePack
{
    public const string Version = "1.0";

    internal static readonly IReadOnlyList<DomainRule> Rules = Array.AsReadOnly(new[]
    {
        new DomainRule("Combat", "DOMAIN_COMBAT_TEXT", ["combat", "weapon", "damage"]),
        new DomainRule("Cyberware", "DOMAIN_CYBERWARE_TEXT", ["cyberware"]),
        new DomainRule("Player", "DOMAIN_PLAYER_TEXT", ["player"]),
        new DomainRule("UI", "DOMAIN_UI_TEXT", ["ui", "ink", "widget", "hud"]),
        new DomainRule("Vehicles", "DOMAIN_VEHICLES_TEXT", ["vehicle", "vehicles"]),
    });

    public static IReadOnlyList<string> DomainIds { get; } = Array.AsReadOnly(
        Rules.Select(rule => rule.DomainId).Append("Unknown").OrderBy(value => value, StringComparer.Ordinal).ToArray());

    internal sealed record DomainRule(string DomainId, string RuleId, IReadOnlyList<string> Tokens);
}
