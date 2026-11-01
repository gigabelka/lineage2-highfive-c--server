using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.AI;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Effects;

/// <summary>
/// The effects of the aggro and the corpse: a skill that draws the aggro of a monster and of its clan, one that clears the hate, one that consumes a corpse,
/// and one that locks the target of a character. Each skill is applied the way the skill flow applies its general effects.
/// </summary>
public sealed class AggroEffectTests
{
    [Fact]
    public void GetAgro_makes_the_monster_and_its_clan_in_range_attack_the_caster()
    {
        var fixture = WorldFixture.Create();
        var caster = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Caster");
        var monster = Mob(fixture, clanHelpRange: 300, clans: ["ORC"]);
        var member = Mob(fixture, clanHelpRange: 300, clans: ["ORC"]);
        caster.SpawnMe(0, 0, 0);
        monster.SpawnMe(100, 0, 0);
        member.SpawnMe(150, 0, 0);
        var skill = MakeSkill("GetAgro");

        skill.ApplyEffects(caster, monster, instant: true, abnormalTime: 0);

        monster.Ai.Intention.Should().Be(Intention.Attack);
        monster.Ai.Target.Should().BeSameAs(caster);
        member.Ai.Intention.Should().Be(Intention.Attack, "the clan in range is drawn too");
        member.Ai.Target.Should().BeSameAs(caster);
        member.GetHating(caster).Should().Be(200, "the clan gets the aggro value of the effect");
    }

    [Fact]
    public void DeleteHate_clears_the_hate_list_of_the_monster_and_sends_it_back_to_watching()
    {
        var fixture = WorldFixture.Create();
        var caster = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Caster");
        var monster = Mob(fixture);
        caster.SpawnMe(0, 0, 0);
        monster.SpawnMe(100, 0, 0);
        var skill = MakeSkill("DeleteHate");

        // The effect rolls its chance, as the reference's does, so one application may fail. Each try puts the hate back first. The chance of this
        // monster against this caster is well above zero, so 200 tries miss every time only with a vanishing probability.
        var cleared = false;
        for (var attempt = 0; attempt < 200 && !cleared; attempt++)
        {
            monster.AddDamageHate(caster, 0, 500);
            monster.Ai.SetIntentionAttack(caster);
            skill.ApplyEffects(caster, monster, instant: true, abnormalTime: 0);
            cleared = monster.GetMostHated() is null;
        }

        cleared.Should().BeTrue("the effect clears the hate list on one of its tries");
        monster.Ai.Intention.Should().Be(Intention.Active);
    }

    [Fact]
    public void ConsumeBody_removes_a_dead_monster_at_once_when_the_skill_has_no_start_effect()
    {
        var fixture = WorldFixture.Create();
        var caster = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Caster");
        var corpse = Mob(fixture);
        caster.SpawnMe(0, 0, 0);
        corpse.SpawnMe(50, 0, 0);
        corpse.ReduceCurrentHp(corpse.CurrentHp + 1, caster, null);
        var skill = MakeSkill("ConsumeBody");

        skill.ApplyEffects(caster, corpse, instant: true, abnormalTime: 0);

        corpse.IsSpawned.Should().BeFalse();
    }

    [Fact]
    public void ConsumeBody_does_nothing_to_a_living_monster()
    {
        var fixture = WorldFixture.Create();
        var caster = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Caster");
        var living = Mob(fixture);
        caster.SpawnMe(0, 0, 0);
        living.SpawnMe(50, 0, 0);
        var skill = MakeSkill("ConsumeBody");

        skill.ApplyEffects(caster, living, instant: true, abnormalTime: 0);

        living.IsSpawned.Should().BeTrue();
    }

    [Fact]
    public void TargetMe_locks_the_target_of_a_character_on_the_caster_and_releases_it_when_the_effect_ends()
    {
        var fixture = WorldFixture.Create();
        var caster = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Caster");
        var target = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Target");
        caster.SpawnMe(0, 0, 0);
        target.SpawnMe(50, 0, 0);
        var skill = MakeSkill("TargetMe");
        var effect = skill.GetEffects(EffectScope.General).Single();

        effect.OnStart(caster, target, skill);
        target.LockedTarget.Should().BeSameAs(caster);

        effect.OnExit(caster, target, skill);
        target.LockedTarget.Should().BeNull();
    }

    private static Skill MakeSkill(string effectName) => SkillFixtures.Make(
        SkillFixtures.Level(
            4200,
            1,
            SkillFixtures.Values(("operateType", "A1"), ("targetType", "ONE"), ("isMagic", "0"), ("hitTime", "500")),
            SkillFixtures.Scoped(EffectScope.General, SkillFixtures.Effect(effectName))),
        new DatapackEffectFactory());

    private static TestMonster Mob(WorldFixture fixture, int clanHelpRange = 0, string[]? clans = null) =>
        new(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Mob(20583, clanHelpRange: clanHelpRange, clans: clans));
}
