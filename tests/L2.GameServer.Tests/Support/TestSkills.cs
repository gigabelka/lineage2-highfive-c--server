using L2.GameServer.Skills;

namespace L2.GameServer.Tests.Support;

/// <summary>The skill settings of the shipped <c>Player.ini</c>, with no override, for the tests that do not read the configuration.</summary>
internal static class TestSkills
{
    public static SkillSettings Default { get; } = new(
        MaxBuffAmount: 20,
        MaxTriggeredBuffAmount: 12,
        MaxDanceAmount: 12,
        EffectTickRatio: 666,
        MinAbnormalStateSuccessRate: 10,
        MaxAbnormalStateSuccessRate: 90,
        DurationOverrides: new Dictionary<int, int>(),
        ReuseOverrides: new Dictionary<int, int>());
}
