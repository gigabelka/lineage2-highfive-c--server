using FluentAssertions;
using L2.GameServer.Skills;
using L2.GameServer.Skills.Targets;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Skills.Targets;

public sealed class TargetHandlersTests
{
    private static readonly TargetType[] WithoutHandler = [TargetType.AreaUndead, TargetType.Corpse, TargetType.None, TargetType.Undead];

    [Fact]
    public void The_table_holds_the_34_handlers_of_the_reference()
    {
        TargetHandlers.Count.Should().Be(34);
    }

    [Fact]
    public void Every_other_target_type_has_the_handler_for_its_own_type()
    {
        foreach (var type in Enum.GetValues<TargetType>().Except(WithoutHandler))
        {
            var handler = TargetHandlers.Find(type);
            handler.Should().NotBeNull(because: $"{type} has a handler in the reference");
            handler!.TargetType.Should().Be(type);
        }
    }

    [Fact]
    public void The_four_types_with_no_handler_in_the_reference_have_none_here()
    {
        foreach (var type in WithoutHandler)
        {
            TargetHandlers.Find(type).Should().BeNull();
        }
    }

    [Fact]
    public void A_skill_of_a_type_with_no_handler_reaches_nothing()
    {
        var world = new TargetWorld();
        var caster = world.Player("Caster");
        var skill = TargetWorld.Skill(1, "UNDEAD");

        skill.GetTargetList(caster, onlyFirst: false, target: null).Should().BeEmpty();
    }
}
