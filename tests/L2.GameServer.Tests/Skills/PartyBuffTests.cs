using FluentAssertions;
using L2.GameServer.Stats;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Skills;

/// <summary>
/// A party buff, cast by a member, lands on every member in range when the cast lands, and on no one else. The buff's stat function is the proof of its
/// effect: it adds to the physical attack of each member it reaches.
/// </summary>
public sealed class PartyBuffTests
{
    private readonly TargetWorld _world = new();

    [Fact]
    public void A_party_buff_lands_on_every_member_in_range_when_the_skill_lands()
    {
        var leader = _world.Player("Leader");
        var mate = _world.Player("Mate", x: 100);
        var second = _world.Player("Second", x: 200);
        var far = _world.Player("Far", x: 5000);
        _world.Party(leader, mate, second);
        leader.CurrentMp = 100;
        var buff = HandlerFixtures.WithGeneral(
            1,
            [HandlerFixtures.EffectWithFuncs("Buff", SkillFixtures.Func("add", "pAtk", 100))],
            ("operateType", "A2"),
            ("targetType", "PARTY"),
            ("affectRange", "500"),
            ("isMagic", "2"),
            ("hitTime", "500"));
        var before = mate.CalcStat(Stat.PowerAttack, 10, null, null);

        SkillCastFlow.Start(leader, buff, leader).Started.Should().BeTrue();
        for (var step = 0; step < 5; step++)
        {
            _world.Step();
        }

        foreach (var member in new[] { leader, mate, second })
        {
            member.Effects.FindBySkillId(buff.Id).Should().NotBeNull($"{member.Name} is a member in range");
        }

        far.Effects.FindBySkillId(buff.Id).Should().BeNull("the member out of range gets nothing");
        mate.CalcStat(Stat.PowerAttack, 10, null, null).Should().Be(before + 100, "the buff's function is on the member, as it is on the caster");
    }
}
