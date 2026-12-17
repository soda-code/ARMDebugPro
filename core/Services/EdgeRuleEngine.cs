using System.Collections.Concurrent;

namespace ArmDebugPro.Core.Services;

public sealed record EdgeProtectionRule(
    string Id,
    string Condition,
    int DebounceSamples,
    double Hysteresis,
    int CooldownMs,
    string[] Actions,
    bool Enabled = true,
    int TriggerCount = 0,
    DateTimeOffset? LastTriggeredAt = null);

public sealed class EdgeRuleEngine
{
    private readonly ConcurrentDictionary<string, EdgeProtectionRule> _rules = new(StringComparer.Ordinal);

    public EdgeRuleEngine()
    {
        _rules["ovp_guard"] = new EdgeProtectionRule(
            "ovp_guard", "watch.vbus_v > 56.0", 3, 1.5, 1000,
            new[] { "core.halt", "svd.snapshot:TIM1", "diagnostics.run" }, true, 0, null);
        _rules["ocp_guard"] = new EdgeProtectionRule(
            "ocp_guard", "abs(watch.iq_meas) > 25.0", 2, 1.0, 500,
            new[] { "core.halt", "recorder.export" }, true, 0, null);
    }

    public (bool Ok, string? Error) Register(EdgeProtectionRule rule)
    {
        if (string.IsNullOrWhiteSpace(rule.Id) || string.IsNullOrWhiteSpace(rule.Condition))
            return (false, "Rule id and condition are required.");
        if (rule.DebounceSamples < 1 || rule.DebounceSamples > 100)
            return (false, "debounceSamples must be within 1..100.");
        _rules[rule.Id] = rule;
        return (true, null);
    }

    public IReadOnlyList<EdgeProtectionRule> List() => _rules.Values.ToList();
}
