using FluentAssertions;
using L2.GameServer.Data;
using Xunit;

namespace L2.GameServer.Tests.Data;

public sealed class PlayerClassesTests
{
    [Fact]
    public void The_port_keeps_the_89_classes_of_the_reference_that_are_not_kamael()
    {
        PlayerClasses.All.Should().HaveCount(89, "the reference has 103 entries, and the 14 Kamael classes are removed");
    }

    [Fact]
    public void Every_id_is_unique_and_the_kamael_ids_are_absent()
    {
        PlayerClasses.All.Select(player => player.Id).Should().OnlyHaveUniqueItems();
        for (var id = 123; id <= 136; id++)
        {
            PlayerClasses.Find(id).Should().BeNull($"class {id} is a Kamael class");
        }
    }

    [Theory]
    [InlineData(0, Race.Human)]
    [InlineData(10, Race.Human)]
    [InlineData(18, Race.Elf)]
    [InlineData(31, Race.DarkElf)]
    [InlineData(44, Race.Orc)]
    [InlineData(53, Race.Dwarf)]
    public void The_base_class_of_each_starting_race_has_that_race(int classId, Race race)
    {
        PlayerClasses.Get(classId).Race.Should().Be(race);
    }

    [Fact]
    public void A_promoted_class_has_its_parent_and_the_first_class_has_none()
    {
        PlayerClasses.Get(0).ParentId.Should().BeNull("Fighter is the root of the human fighter line");
        PlayerClasses.Get(2).ParentId.Should().Be(1, "Gladiator is promoted from Warrior");
        PlayerClasses.Get(1).ParentId.Should().Be(0, "Warrior is promoted from Fighter");
    }

    [Fact]
    public void Every_parent_named_by_a_class_is_a_class_of_the_table()
    {
        foreach (var player in PlayerClasses.All.Where(player => player.ParentId is not null))
        {
            PlayerClasses.Find(player.ParentId!.Value).Should().NotBeNull($"the parent of {player.Name} must be in the table");
        }
    }

    [Fact]
    public void The_mage_flag_is_set_on_the_mage_classes_only()
    {
        PlayerClasses.Get(10).IsMage.Should().BeTrue("Human Mystic is a mage class");
        PlayerClasses.Get(0).IsMage.Should().BeFalse("Human Fighter is not");
    }

    [Theory]
    [InlineData(14)]
    [InlineData(28)]
    [InlineData(41)]
    [InlineData(96)]
    [InlineData(104)]
    [InlineData(111)]
    public void The_summoner_flag_is_set_on_the_summoner_classes(int classId)
    {
        PlayerClasses.Get(classId).IsSummoner.Should().BeTrue();
    }

    [Fact]
    public void Get_refuses_a_class_that_the_port_does_not_keep()
    {
        var act = () => PlayerClasses.Get(123);

        act.Should().Throw<KeyNotFoundException>();
    }
}
