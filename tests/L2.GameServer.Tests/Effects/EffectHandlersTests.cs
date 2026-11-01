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
    public void The_first_wave_has_the_effects_the_trainer_profiles_and_the_roster_use()
    {
        var firstWave = new[]
        {
            "Buff", "Debuff", "DefenceTrait", "Root", "Sleep", "Stun", "MpConsumePerLevel", "DamOverTime",
            "Heal", "CpHeal", "ManaHeal", "ManaHealByLevel", "HpByLevel",
            "MagicalDamage", "PhysicalDamage", "HpDrain", "FatalBlow",
            "Resurrection", "DispelBySlot",
        };

        EffectHandlers.Count.Should().Be(firstWave.Length);
        EffectHandlers.Names.Should().BeEquivalentTo(firstWave);
    }

    [Fact]
    public void A_stub_refuses_to_be_created_and_names_itself()
    {
        var act = () => EffectHandlers.Create(HandlerFixtures.Effect("Summon"));

        act.Should().Throw<NotSupportedException>().WithMessage("*Summon*");
        EffectHandlers.IsImplemented("Summon").Should().BeFalse("the servitor of M10a is not in the table");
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
