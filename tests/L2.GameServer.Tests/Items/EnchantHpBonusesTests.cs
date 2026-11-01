using FluentAssertions;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The enchant HP table of <c>stats/enchantHPBonus.xml</c>: the six grades, the row an enchant level takes, the clamp at the last row and the full
/// armour's 1.5 multiplier, as the reference's <c>EnchantItemHPBonusData</c> gives them.
/// </summary>
public sealed class EnchantHpBonusesTests
{
    [Fact]
    public void The_shipped_table_holds_every_grade_of_the_datapack()
    {
        var table = Load();

        table.Count.Should().Be(6, "the file has a row for NONE, D, C, B, A and S");
    }

    [Fact]
    public void The_bonus_is_its_grade_row_at_its_level_and_zero_without_an_enchant()
    {
        var table = Load();

        table.BonusOf(Item(ItemGrade.D, BodyPart.Chest, 0)).Should().Be(0, "an item at level 0 adds nothing");
        table.BonusOf(Item(ItemGrade.D, BodyPart.Chest, 4)).Should().Be(9);
        table.BonusOf(Item(ItemGrade.D, BodyPart.Chest, 5)).Should().Be(26);
    }

    [Fact]
    public void A_full_armour_gets_half_again_as_much_and_the_last_row_covers_the_levels_above_it()
    {
        var table = Load();

        table.BonusOf(Item(ItemGrade.D, BodyPart.FullArmor, 5)).Should().Be(39, "26 times the reference's full armour modifier of 1.5");
        table.BonusOf(Item(ItemGrade.D, BodyPart.Chest, 99)).Should().Be(389, "the table clamps at its last row");
    }

    [Fact]
    public void The_ungraded_row_is_read_like_the_others_even_though_no_item_is_given_the_function_for_it()
    {
        Load().BonusOf(Item(ItemGrade.None, BodyPart.Chest, 4)).Should().Be(4, "the file's NONE row has its own values; the item loader gives the function only to graded pieces");
    }

    private static EnchantHpBonuses Load() =>
        EnchantHpBonuses.Load(Path.Combine(RepositoryPaths.DatapackRoot, "data", "stats", "enchantHPBonus.xml"));

    private static ItemInstance Item(ItemGrade grade, BodyPart bodyPart, int enchant) =>
        new(1, new ItemTemplate(1, "Test", ItemKind.Armor, bodyPart, Grade: grade), 1, enchant, ItemLocation.Inventory, 0);
}
