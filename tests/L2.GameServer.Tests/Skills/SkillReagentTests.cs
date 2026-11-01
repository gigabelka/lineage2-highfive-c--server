using System.Globalization;
using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Items;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Skills;

/// <summary>
/// The item a skill spends: a character that lacks it is refused before anything changes, and one that has it gives up the count when its cast starts. The
/// reagent of Summon Kat the Cat is a Spirit Ore; the test datapack's stackable etc item stands in for it.
/// </summary>
public sealed class SkillReagentTests
{
    /// <summary>The stand-in for the reagent, a stackable etc item of the test datapack.</summary>
    private const int Reagent = 5588;

    [Fact]
    public void A_skill_that_spends_an_item_is_refused_without_it_and_starts_no_cast_and_no_reuse()
    {
        var fixture = WorldFixture.Create();
        var caster = Caster(fixture, new PlayerInventory([]));
        caster.SpawnMe(0, 0, 0);
        var skill = HandlerFixtures.General(1111, ("itemConsumeId", Reagent.ToString(CultureInfo.InvariantCulture)), ("itemConsumeCount", "2"));

        var start = SkillCastFlow.Start(caster, skill, caster);

        start.Refusal.Should().Be(SkillCastRefusal.ItemMissing);
        caster.IsCastingNow.Should().BeFalse();
        caster.IsSkillDisabled(skill).Should().BeFalse("a refused cast starts no reuse");
    }

    [Fact]
    public void A_skill_that_spends_an_item_takes_the_count_from_the_inventory_when_its_cast_starts()
    {
        var fixture = WorldFixture.Create();
        var stock = new ItemInstance(WorldFixture.NextObjectId(), TestDatapack.Shared.Items.Find(Reagent)!, 5, 0, ItemLocation.Inventory, 0);
        var caster = Caster(fixture, new PlayerInventory([stock]));
        caster.SpawnMe(0, 0, 0);
        var skill = HandlerFixtures.General(1111, ("itemConsumeId", Reagent.ToString(CultureInfo.InvariantCulture)), ("itemConsumeCount", "2"));

        var start = SkillCastFlow.Start(caster, skill, caster);

        start.Refusal.Should().BeNull("the character holds the two it spends");
        caster.Inventory.GetItemCount(Reagent).Should().Be(3);
    }

    [Fact]
    public void A_creature_with_no_inventory_spends_nothing_on_a_skill_that_names_an_item()
    {
        var fixture = WorldFixture.Create();
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        monster.SpawnMe(0, 0, 0);
        var skill = HandlerFixtures.General(1111, ("itemConsumeId", Reagent.ToString(CultureInfo.InvariantCulture)), ("itemConsumeCount", "2"));

        var start = SkillCastFlow.Start(monster, skill, monster);

        start.Refusal.Should().BeNull("the reference checks an item only for a creature that has an inventory");
    }

    private static Player Caster(WorldFixture fixture, PlayerInventory inventory) =>
        new(fixture.Registry, CharacterRecords.Create(WorldFixture.NextObjectId(), "Caster", account: "account"), PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, inventory);
}
