using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Combat;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Items;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// What the items do to the character that wears and carries them: the class of its attack, its arrows, its shots and automatic shots, the functions of a worn
/// item, and the weight and grade penalties.
/// </summary>
public sealed class PlayerItemsTests
{
    private readonly WorldFixture _fixture = WorldFixture.Create();

    [Fact]
    public void A_worn_bow_gives_the_attack_its_class_and_an_arrow_is_spent_from_the_inventory()
    {
        var bow = new ItemTemplate(1, "Bow", ItemKind.Weapon, BodyPart.LRHand, WeaponType: WeaponType.Bow);
        var arrow = new ItemTemplate(17, "Arrow", ItemKind.EtcItem, BodyPart.None, Stackable: true, EtcType: EtcItemType.Arrow);
        var player = Wearer(Carry(bow), Carry(arrow, 3));
        player.Inventory.Equip(player.Inventory.Items[0]);

        player.AttackType.Should().Be(WeaponType.Bow);
        var ammunition = player.Ammunition;
        ammunition.Should().NotBeNull("a bow shoots");
        ammunition!.TryConsume().Should().BeTrue();
        player.Inventory.GetItemCount(17).Should().Be(2, "one arrow is spent");
    }

    [Fact]
    public void A_bow_without_arrows_cannot_shoot()
    {
        var bow = new ItemTemplate(1, "Bow", ItemKind.Weapon, BodyPart.LRHand, WeaponType: WeaponType.Bow);
        var player = Wearer(Carry(bow));
        player.Inventory.Equip(player.Inventory.Items[0]);

        player.Ammunition!.TryConsume().Should().BeFalse("there is no arrow to spend");
    }

    [Fact]
    public void A_character_with_no_weapon_has_no_ammunition_and_keeps_the_class_attack()
    {
        var player = Wearer();

        player.Ammunition.Should().BeNull();
        player.AttackType.Should().Be(player.Base.AttackType, "without a weapon the class of the template gives the attack");
    }

    [Fact]
    public void A_shot_charges_its_kind_and_spends_the_number_of_shots_the_weapon_takes()
    {
        var sword = new ItemTemplate(2369, "Sword", ItemKind.Weapon, BodyPart.RHand, Grade: ItemGrade.D, SoulShots: 2);
        var soulshot = new ItemTemplate(1463, "Soulshot D", ItemKind.EtcItem, BodyPart.None, Grade: ItemGrade.D, Stackable: true, Handler: "SoulShots");
        var player = Wearer(Carry(sword), Carry(soulshot, 5));
        player.Inventory.Equip(player.Inventory.Items[0]);

        player.UseShot(player.Inventory.Items[1]).Should().BeTrue();

        player.IsChargedShot(ShotType.SoulShot).Should().BeTrue();
        player.Inventory.GetItemCount(1463).Should().Be(3, "the sword takes two soulshots at a time");
    }

    [Fact]
    public void A_shot_of_another_grade_than_the_weapon_is_refused()
    {
        var sword = new ItemTemplate(2369, "Sword", ItemKind.Weapon, BodyPart.RHand, Grade: ItemGrade.D);
        var soulshot = new ItemTemplate(1464, "Soulshot C", ItemKind.EtcItem, BodyPart.None, Grade: ItemGrade.C, Stackable: true, Handler: "SoulShots");
        var player = Wearer(Carry(sword), Carry(soulshot, 5));
        player.Inventory.Equip(player.Inventory.Items[0]);

        player.UseShot(player.Inventory.Items[1]).Should().BeFalse("the shot does not match the weapon's grade");
        player.Inventory.GetItemCount(1464).Should().Be(5, "nothing was spent");
    }

    [Fact]
    public void A_shot_is_refused_while_its_kind_is_already_charged()
    {
        var sword = new ItemTemplate(2369, "Sword", ItemKind.Weapon, BodyPart.RHand, Grade: ItemGrade.D);
        var soulshot = new ItemTemplate(1463, "Soulshot D", ItemKind.EtcItem, BodyPart.None, Grade: ItemGrade.D, Stackable: true, Handler: "SoulShots");
        var player = Wearer(Carry(sword), Carry(soulshot, 5));
        player.Inventory.Equip(player.Inventory.Items[0]);
        player.UseShot(player.Inventory.Items[1]);

        player.UseShot(player.Inventory.Items[1]).Should().BeFalse("one soulshot is charged for the next attack already");
    }

    [Fact]
    public void The_automatic_shot_is_charged_before_an_attack_while_the_character_has_it()
    {
        var sword = new ItemTemplate(2369, "Sword", ItemKind.Weapon, BodyPart.RHand, Grade: ItemGrade.D);
        var soulshot = new ItemTemplate(1463, "Soulshot D", ItemKind.EtcItem, BodyPart.None, Grade: ItemGrade.D, Stackable: true, Handler: "SoulShots");
        var player = Wearer(Carry(sword), Carry(soulshot, 2));
        player.Inventory.Equip(player.Inventory.Items[0]);
        player.AddAutoShot(1463);

        player.UseAutoShots();

        player.IsChargedShot(ShotType.SoulShot).Should().BeTrue();
        player.Inventory.GetItemCount(1463).Should().Be(1);
    }

    [Fact]
    public void A_worn_items_functions_change_the_stat_and_taking_the_item_off_restores_it()
    {
        var sword = new ItemTemplate(2369, "Sword", ItemKind.Weapon, BodyPart.RHand, Funcs: [new FuncTemplate("add", "pAtk", -1, 10, null, null)]);
        var player = Wearer(Carry(sword));
        var before = player.CalcStat(Stat.PowerAttack, 0, null, null);

        player.Inventory.Equip(player.Inventory.Items[0]);
        var worn = player.CalcStat(Stat.PowerAttack, 0, null, null);
        player.Inventory.Unequip(player.Inventory.Items[0]);
        var after = player.CalcStat(Stat.PowerAttack, 0, null, null);

        worn.Should().BeGreaterThan(before, "the sword adds its function to the physical attack");
        after.Should().Be(before, "the sword's function goes with it");
    }

    [Fact]
    public void The_weight_penalty_level_follows_the_share_of_the_weight_limit()
    {
        var player = Wearer();
        var limit = player.MaxLoad;
        limit.Should().BeGreaterThan(0);

        // An item of one unit, so that the count is the load. The count rounds up, so that the load is at least the share named, in thousandths of the limit.
        var weight = new ItemTemplate(57, "Weight", ItemKind.EtcItem, BodyPart.None, Weight: 1, Stackable: true);
        var expected = new (int Permille, int Level)[] { (490, 0), (500, 1), (670, 2), (800, 3), (1000, 4) };
        foreach (var (permille, level) in expected)
        {
            var count = (limit * permille + 999) / 1000;
            var inventory = new PlayerInventory([], WorldFixture.NextObjectId);
            inventory.AddItem(weight, count);
            var character = Wearer(inventory);

            character.WeightPenaltyLevel().Should().Be(level, $"the load is {permille} thousandths of the limit");
        }
    }

    [Fact]
    public void The_weapon_grade_penalty_is_how_far_the_grade_is_above_the_expertise_and_the_expertise_is_zero_here()
    {
        var sword = new ItemTemplate(2369, "Sword", ItemKind.Weapon, BodyPart.RHand, Grade: ItemGrade.D);
        var player = Wearer(Carry(sword));
        player.Inventory.Equip(player.Inventory.Items[0]);

        player.WeaponGradePenaltyLevel().Should().Be(1, "a D weapon is one grade above the untrained character");
    }

    [Fact]
    public void The_armour_grade_penalty_reads_the_highest_grade_worn_other_than_the_weapon()
    {
        var sword = new ItemTemplate(2369, "Sword", ItemKind.Weapon, BodyPart.RHand, Grade: ItemGrade.S);
        var armour = new ItemTemplate(1146, "Shirt", ItemKind.Armor, BodyPart.Chest, Grade: ItemGrade.B);
        var player = Wearer(Carry(sword), Carry(armour));
        player.Inventory.Equip(player.Inventory.Items[0]);
        player.Inventory.Equip(player.Inventory.Items[1]);

        player.ArmorGradePenaltyLevel().Should().Be(3, "the armour is grade B and the weapon does not count");
        player.WeaponGradePenaltyLevel().Should().Be(4, "the weapon is grade S, four grades above the untrained character, the most the penalty goes");
    }

    [Fact]
    public void An_enchanted_weapon_adds_the_reference_bonus_to_its_attack()
    {
        var sword = new ItemTemplate(2369, "Sword", ItemKind.Weapon, BodyPart.RHand, Grade: ItemGrade.D);
        var item = new ItemInstance(WorldFixture.NextObjectId(), sword, 1, 4, ItemLocation.Inventory, 0);
        var function = EnchantFuncs.Create(new FuncTemplate("enchant", "pAtk", 0, 0, null, null), item, null);

        function.Calc(Wearer(), null, null, 100).Should().Be(110,
            "a D-grade one-handed weapon adds 2 per level for the first three levels and 4 for each level above the third");

        item.EnchantLevel = 0;

        function.Calc(Wearer(), null, null, 100).Should().Be(100, "an item at level 0 adds nothing");
    }

    [Fact]
    public void An_enchanted_piece_of_armour_adds_one_defence_per_level_and_three_for_each_level_above_the_third()
    {
        var chest = new ItemTemplate(1, "Chest", ItemKind.Armor, BodyPart.Chest, Grade: ItemGrade.D);
        var item = new ItemInstance(WorldFixture.NextObjectId(), chest, 1, 5, ItemLocation.Inventory, 0);
        var function = EnchantFuncs.Create(new FuncTemplate("enchant", "pDef", 0, 0, null, null), item, null);

        function.Calc(Wearer(), null, null, 100).Should().Be(109,
            "the level is capped at three for the defence, which is 3, and the two levels above add 3 each");
    }

    [Fact]
    public void An_item_enchanted_while_worn_raises_the_stat_it_changes()
    {
        var sword = new ItemTemplate(2369, "Sword", ItemKind.Weapon, BodyPart.RHand, Grade: ItemGrade.D,
            Funcs: [new FuncTemplate("enchant", "pAtk", 0, 0, null, null)]);
        var player = Wearer(Carry(sword));
        var item = player.Inventory.Items[0];
        player.Inventory.Equip(item);
        var unenchanted = player.PAtk(null);

        item.EnchantLevel = 4;

        player.PAtk(null).Should().BeGreaterThan(unenchanted, "the function is added when the item is worn and reads the level when it is calculated");
    }

    [Fact]
    public void An_enchanted_piece_of_armour_adds_its_grade_table_hp()
    {
        var chest = new ItemTemplate(1, "Chest", ItemKind.Armor, BodyPart.Chest, Grade: ItemGrade.D,
            Funcs: [new FuncTemplate("enchanthp", "maxHp", -1, 0, null, null)]);
        var inventory = new PlayerInventory([Carry(chest)], () => WorldFixture.NextObjectId())
        {
            EnchantHpBonuses = EnchantHpBonuses.Load(Path.Combine(RepositoryPaths.DatapackRoot, "data", "stats", "enchantHPBonus.xml")),
        };
        var player = Wearer(inventory);
        var item = inventory.Items[0];
        inventory.Equip(item);
        var unenchanted = player.MaxHp;

        item.EnchantLevel = 4;

        player.MaxHp.Should().Be(unenchanted + 9, "the D-grade table gives 9 HP at +4");
    }

    private Player Wearer(params ItemInstance[] items) => Wearer(new PlayerInventory(items, () => WorldFixture.NextObjectId()));

    private Player Wearer(PlayerInventory inventory) =>
        new(_fixture.Registry, CharacterRecords.Create(WorldFixture.NextObjectId(), "Wearer", account: "account"), PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, inventory);

    private static ItemInstance Carry(ItemTemplate template, long count = 1) => new(WorldFixture.NextObjectId(), template, count, 0, ItemLocation.Inventory, 0);
}
