using ArmDebugPro.Core.Services;

namespace ArmDebugPro.Core.Tests;

public class EdgeRuleEngineTests
{
    [Fact]
    public void Register_RejectsMissingCondition()
    {
        var engine = new EdgeRuleEngine();

        var (ok, error) = engine.Register(new EdgeProtectionRule("bad", "", 1, 0, 0, new[] { "core.halt" }));

        Assert.False(ok);
        Assert.Contains("required", error);
    }

    [Fact]
    public void Register_RejectsOutOfRangeDebounce()
    {
        var engine = new EdgeRuleEngine();

        var (ok, error) = engine.Register(new EdgeProtectionRule("bad2", "watch.x > 1", 0, 0, 100, new[] { "core.halt" }));

        Assert.False(ok);
        Assert.Contains("debounce", error);
    }

    [Fact]
    public void Register_AcceptsValidRule()
    {
        var engine = new EdgeRuleEngine();

        var (ok, error) = engine.Register(new EdgeProtectionRule("custom", "watch.x > 1", 3, 0.5, 100, new[] { "core.halt" }));

        Assert.True(ok, error);
        Assert.Contains(engine.List(), r => r.Id == "custom" && r.DebounceSamples == 3);
    }
}
