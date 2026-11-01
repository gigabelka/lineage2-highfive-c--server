using FluentAssertions;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Actors;

public sealed class NpcClanTests
{
    private readonly WorldFixture _world = WorldFixture.Create();

    private TestMonster Monster(int id, params string[] clans) => new(_world.Registry, id, NpcFixtures.Template(id, 40, "Monster", 80, 174, clans));

    [Fact]
    public void The_template_reads_the_clans_of_its_clan_list_and_a_template_with_none_names_none()
    {
        Monster(1, "ORC", "PIG").Clans.Should().HaveCount(2).And.Contain("ORC").And.Contain("PIG");
        Monster(2).Clans.Should().BeEmpty();
    }

    [Fact]
    public void Two_npcs_are_in_one_clan_when_they_name_a_clan_in_common()
    {
        var orc = Monster(1, "ORC");

        orc.IsInMyClan(Monster(2, "ORC", "PIG")).Should().BeTrue();
        orc.IsInMyClan(Monster(3, "PIG")).Should().BeFalse();
    }

    [Fact]
    public void The_clan_ALL_is_every_clan()
    {
        Monster(1, "ALL").IsInMyClan(Monster(2, "PIG")).Should().BeTrue();
    }

    [Fact]
    public void An_npc_with_no_clan_is_in_no_clan_and_no_clan_is_in_it()
    {
        var loner = Monster(1);

        loner.IsInMyClan(Monster(2, "ORC")).Should().BeFalse();
        Monster(3, "ORC").IsInMyClan(loner).Should().BeFalse();
    }
}
