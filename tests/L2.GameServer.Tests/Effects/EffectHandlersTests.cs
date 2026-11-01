using FluentAssertions;
using L2.GameServer.Documents.Registries;
using L2.GameServer.Effects;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Effects;

/// <summary>
/// The table of the effects that have a handler: each name is a name of the registry and of the catalogue, a stub refuses to be created with its own name,
/// and the handler the table makes is the one of its name.
/// </summary>
public sealed class EffectHandlersTests
{
    [Fact]
    public void Every_handler_name_is_a_name_of_the_registry_and_of_the_catalogue()
    {
        EffectHandlers.Names.Should().OnlyContain(name => EffectRegistry.Find(name) != null);
        EffectHandlers.Names.Should().OnlyContain(name => EffectCatalogue.Find(name) != null);
    }

    [Fact]
    public void The_first_three_waves_are_the_handlers_the_table_has()
    {
        // The first wave is the effects the trainer profiles and the roster use; the second is the restores, the damage variants and the flags that need no
        // state of a later milestone; the third is the cancel of a slot, the immobilised state, the cloak slot and the triggers.
        var firstWave = new[]
        {
            "Buff", "Debuff", "DefenceTrait", "Root", "Sleep", "Stun", "MpConsumePerLevel", "DamOverTime",
            "Heal", "CpHeal", "ManaHeal", "ManaHealByLevel", "HpByLevel",
            "MagicalDamage", "PhysicalDamage", "HpDrain", "FatalBlow",
            "Resurrection", "DispelBySlot",
        };
        var secondWave = new[]
        {
            "AttackTrait", "BlockAbnormalSlot", "CpDamPercent", "CpHealOverTime", "CpHealPercent", "DamOverTimePercent", "DispelAll",
            "DispelBySlotProbability", "Fear", "HealOverTime", "HealPercent", "Invincible", "Lethal", "MagicalDamageMp", "MagicalSoulDamage",
            "ManaDamOverTime", "ManaHealOverTime", "ManaHealPercent", "MaxCp", "MaxHp", "Mute", "Paralyze", "Petrification", "PhysicalMute",
            "PhysicalSoulDamage", "SilentMove", "StaticDamage",
        };
        var thirdWave = new[]
        {
            "DispelByCategory", "EnableCloak", "ImmobileBuff", "TriggerSkillByAvoid", "TriggerSkillByDamageDealt",
            "TriggerSkillByDamageReceived", "TriggerSkillBySkill",
        };
        // The M7 wave: the aggro of a skill, the lock of a character's target, the clearing of the hate, and the consumption of a corpse.
        var seventhWave = new[] { "ConsumeBody", "DeleteHate", "GetAgro", "TargetMe" };
        // The M10a wave: the Summon effect, which makes the servitor of a summoning skill.
        var tenthWave = new[] { "Summon" };
        // The M9b wave: the two restorations that give the items of a capsule or an extractable item.
        var itemWave = new[] { "Restoration", "RestorationRandom" };

        EffectHandlers.Count.Should().Be(firstWave.Length + secondWave.Length + thirdWave.Length + seventhWave.Length + tenthWave.Length + itemWave.Length);
        EffectHandlers.Names.Should().BeEquivalentTo(firstWave.Concat(secondWave).Concat(thirdWave).Concat(seventhWave).Concat(tenthWave).Concat(itemWave));
    }

    [Fact]
    public void A_stub_refuses_to_be_created_and_names_itself()
    {
        var act = () => EffectHandlers.Create(HandlerFixtures.Effect("SummonTrap"));

        act.Should().Throw<NotSupportedException>().WithMessage("*SummonTrap*");
        EffectHandlers.IsImplemented("SummonTrap").Should().BeFalse("a summoned trap is not in the table");
        EffectHandlers.IsImplemented("Summon").Should().BeTrue("the servitor of M10a is in the table");
    }

    [Fact]
    public void The_table_makes_the_effect_of_its_name_with_the_type_and_the_instant_of_the_catalogue()
    {
        var heal = EffectHandlers.Create(HandlerFixtures.Effect("Heal", 0, ("power", "50")));
        var buff = EffectHandlers.Create(HandlerFixtures.Effect("Buff", 2));

        heal.Should().BeOfType<Heal>();
        heal.IsInstant.Should().BeTrue();
        buff.Should().BeOfType<Buff>();
        buff.IsInstant.Should().BeFalse();
        buff.Ticks.Should().Be(2);
    }
}
