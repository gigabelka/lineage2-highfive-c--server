using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Combat;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Effects;

/// <summary>
/// The four trigger effects: each casts a skill of the skill table when its creature hits, is hit, avoids an attack or starts a skill. The skills are
/// built from the datapack values given, so a test checks what the trigger does to the buff of its target, and the attack and the skill use that raise the
/// notices come from the port's own paths.
/// </summary>
public sealed class TriggerEffectTests
{
    /// <summary>The trigger skill: a continuous buff on the creature it reaches, which the tests count.</summary>
    private const int BuffTrigger = 900;

    /// <summary>The same buff with a reuse delay, which the reuse test needs.</summary>
    private const int ReusedTrigger = 901;

    private static readonly SkillTemplate[] Triggers =
    [
        SkillFixtures.Level(BuffTrigger, 1, SkillFixtures.Values(("operateType", "A2"), ("targetType", "ONE")), SkillFixtures.Scoped(EffectScope.General, HandlerFixtures.Effect("Buff"))),
        SkillFixtures.Level(ReusedTrigger, 1, SkillFixtures.Values(("operateType", "A2"), ("targetType", "ONE"), ("reuseDelay", "10000")), SkillFixtures.Scoped(EffectScope.General, HandlerFixtures.Effect("Buff"))),
    ];

    private readonly TargetWorld _world = new(skillTable: Table());

    /// <summary>The table of the triggers above, by their id and level, and nothing else.</summary>
    private static SkillTable Table()
    {
        var byKey = Triggers.ToDictionary(level => (level.SkillId, level.Level));
        return new SkillTable((id, level) => byKey.GetValueOrDefault((id, level)), TestSkills.Default, new DatapackEffectFactory());
    }

    /// <summary>A skill that gives one trigger effect to the creature it is applied to, as a continuous buff.</summary>
    private static Skill Holder(int id, string effect, params (string Name, string Value)[] parameters) =>
        HandlerFixtures.WithGeneral(id, [HandlerFixtures.Effect(effect, 0, parameters)], ("operateType", "A2"), ("targetType", "SELF"));

    [Fact]
    public void A_damage_dealt_trigger_casts_its_skill_on_the_target_when_the_attacker_hits()
    {
        var attacker = _world.Monster(0, 0);
        var target = _world.Monster(10, 0);
        Holder(800, "TriggerSkillByDamageDealt", ("skillId", "900"), ("skillLevel", "1"), ("targetType", "ONE"))
            .ApplyEffects(attacker, attacker, instant: false, abnormalTime: 10);

        attacker.NotifyDamage(target, 25, critical: false);

        target.Effects.BuffCount.Should().Be(1, "the skill's target is the one that was hit");
    }

    [Fact]
    public void A_damage_dealt_trigger_that_needs_a_critical_hit_does_not_fire_on_a_normal_one()
    {
        var attacker = _world.Monster(0, 0);
        var target = _world.Monster(10, 0);
        Holder(800, "TriggerSkillByDamageDealt", ("skillId", "900"), ("skillLevel", "1"), ("targetType", "ONE"), ("isCritical", "true"))
            .ApplyEffects(attacker, attacker, instant: false, abnormalTime: 10);

        attacker.NotifyDamage(target, 25, critical: false);
        target.Effects.IsEmpty.Should().BeTrue("the trigger needs a critical hit");

        attacker.NotifyDamage(target, 25, critical: true);
        target.Effects.BuffCount.Should().Be(1, "a critical hit is the one the trigger needs");
    }

    [Fact]
    public void A_damage_dealt_trigger_that_names_a_weapon_does_not_fire_for_an_attacker_without_one()
    {
        var attacker = _world.Monster(0, 0);
        var target = _world.Monster(10, 0);
        Holder(800, "TriggerSkillByDamageDealt", ("skillId", "900"), ("skillLevel", "1"), ("targetType", "ONE"), ("allowWeapons", "SWORD,BLUNT"))
            .ApplyEffects(attacker, attacker, instant: false, abnormalTime: 10);

        attacker.NotifyDamage(target, 25, critical: false);

        target.Effects.IsEmpty.Should().BeTrue("a monster has no weapon, so none of the listed types is in its hand");
    }

    [Fact]
    public void A_damage_received_trigger_casts_on_the_creature_that_was_hit()
    {
        var attacker = _world.Monster(0, 0);
        var target = _world.Monster(10, 0);
        Holder(800, "TriggerSkillByDamageReceived", ("skillId", "900"), ("skillLevel", "1")).ApplyEffects(target, target, instant: false, abnormalTime: 10);

        attacker.NotifyDamage(target, 25, critical: false);

        target.Effects.IsAffectedBySkill(BuffTrigger).Should().BeTrue("the default target type of the trigger is the creature itself");
    }

    [Fact]
    public void A_damage_received_trigger_with_the_one_target_type_is_refused_when_it_is_made()
    {
        var template = HandlerFixtures.Effect("TriggerSkillByDamageReceived", 0, ("skillId", "900"), ("skillLevel", "1"), ("targetType", "ONE"));

        var act = () => EffectHandlers.Create(template);

        act.Should().Throw<NotSupportedException>("the target the attacker chose is tracked from M7");
    }

    [Fact]
    public void A_avoid_trigger_casts_on_the_attacker_when_the_creature_avoids_the_attack()
    {
        var attacker = _world.Monster(0, 0);
        var defender = _world.Monster(10, 0);
        Holder(800, "TriggerSkillByAvoid", ("skillId", "900"), ("skillLevel", "1"), ("targetType", "ONE"))
            .ApplyEffects(defender, defender, instant: false, abnormalTime: 10);

        defender.Effects.IsEmpty.Should().BeFalse("the holder is on the defender");
        attacker.NotifyAttackAvoid(defender);

        attacker.Effects.BuffCount.Should().Be(1, "the trigger reaches the attacker the defender avoided");
    }

    [Fact]
    public void A_skill_trigger_casts_on_the_target_of_the_skill_that_names_it_and_on_no_other()
    {
        var caster = _world.Monster(0, 0);
        var target = _world.Monster(10, 0);
        Holder(800, "TriggerSkillBySkill", ("castSkillId", "555"), ("skillId", "900"), ("skillLevel", "1"), ("targetType", "ONE"))
            .ApplyEffects(caster, caster, instant: false, abnormalTime: 10);

        caster.NotifySkillUse(HandlerFixtures.General(556), target);
        target.Effects.IsEmpty.Should().BeTrue("the skill that starts is not the one the trigger names");

        caster.NotifySkillUse(HandlerFixtures.General(555), target);
        target.Effects.BuffCount.Should().Be(1, "the skill that starts is the one the trigger names");
    }

    [Fact]
    public void A_trigger_that_has_been_stopped_no_longer_fires()
    {
        var attacker = _world.Monster(0, 0);
        var target = _world.Monster(10, 0);
        var holder = Holder(800, "TriggerSkillByDamageDealt", ("skillId", "900"), ("skillLevel", "1"), ("targetType", "ONE"));
        holder.ApplyEffects(attacker, attacker, instant: false, abnormalTime: 10);
        attacker.Effects.StopSkillEffects(SkillFinishType.Removed, holder);

        attacker.NotifyDamage(target, 25, critical: false);

        target.Effects.IsEmpty.Should().BeTrue("ending the buff takes the listener off the creature");
    }

    [Fact]
    public void A_triggered_skill_on_its_reuse_is_not_cast_again_until_the_reuse_ends()
    {
        var attacker = _world.Monster(0, 0);
        var target = _world.Monster(10, 0);
        Holder(800, "TriggerSkillByDamageDealt", ("skillId", "901"), ("skillLevel", "1"), ("targetType", "ONE"))
            .ApplyEffects(attacker, attacker, instant: false, abnormalTime: 10);

        attacker.NotifyDamage(target, 25, critical: false);
        target.Effects.StopAllEffects();
        attacker.NotifyDamage(target, 25, critical: false);

        target.Effects.IsEmpty.Should().BeTrue("the trigger skill has a reuse of ten seconds, which has not ended");
    }

    [Fact]
    public void An_attack_that_lands_raises_the_damage_notice_that_a_damage_dealt_trigger_hears()
    {
        var attacker = _world.Monster(0, 0);
        var target = _world.Monster(10, 0);
        Holder(800, "TriggerSkillByDamageDealt", ("skillId", "900"), ("skillLevel", "1"), ("targetType", "ONE"))
            .ApplyEffects(attacker, attacker, instant: false, abnormalTime: 10);
        target.CurrentHp = target.MaxHp;
        attacker.Attacks.Hit = new PendingHit(target, 30, Critical: false, Missed: false, ShieldDefence.Failed, SoulShot: false, Ranged: false, DueTick: 0);

        var outcome = AttackFlow.Tick(attacker);

        outcome!.Missed.Should().BeFalse();
        target.Effects.BuffCount.Should().Be(1, "the hit that landed is the notice the trigger hears");
    }

    [Fact]
    public void A_missed_attack_raises_the_avoid_notice_that_an_avoid_trigger_hears()
    {
        var attacker = _world.Monster(0, 0);
        var defender = _world.Monster(10, 0);
        Holder(800, "TriggerSkillByAvoid", ("skillId", "900"), ("skillLevel", "1"), ("targetType", "ONE"))
            .ApplyEffects(defender, defender, instant: false, abnormalTime: 10);
        attacker.Attacks.Hit = new PendingHit(defender, 0, Critical: false, Missed: true, ShieldDefence.Failed, SoulShot: false, Ranged: false, DueTick: 0);

        var outcome = AttackFlow.Tick(attacker);

        outcome!.Missed.Should().BeTrue();
        attacker.Effects.BuffCount.Should().Be(1, "the miss is the avoid the defender's trigger hears");
    }
}
