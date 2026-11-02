using FluentAssertions;
using L2.Commons.Database;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.Integration.Tests.Support;
using Xunit;

namespace L2.Integration.Tests.Characters;

/// <summary>
/// The character SQL of <see cref="MySqlCharacterStore"/> against the shipped tables. They run on a throwaway schema and are skipped without
/// <c>L2_TEST_MYSQL</c>.
/// </summary>
public sealed class MySqlCharacterStoreTests
{
    private const string InsertHero = """
        INSERT INTO characters (charId, char_name, account_name, race, classid, base_class, level, maxHp, curHp, maxMp, curMp, sex, face,
            hairStyle, hairColor, x, y, z, title, accesslevel, deletetime, lastAccess, createDate, vitality_points, exp, sp)
        VALUES (1000, 'Hero', 'alice', 2, 31, 31, 3, 120, 110, 60, 50, 1, 1, 2, 3, 82512, 148649, -3495, 'Champion', 0, 0, 500,
            '2026-01-02', 5, 363, 7)
        """;

    private const string InsertHeroRightHand = """
        INSERT INTO items (owner_id, object_id, item_id, count, enchant_level, loc, loc_data, time)
        VALUES (1000, 5001, 2369, 1, 3, 'PAPERDOLL', 5, 0)
        """;

    [SkippableFact]
    public async Task A_character_row_and_its_worn_weapon_are_read_back_for_the_account()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await schema.ExecuteAsync(InsertHero);
        await schema.ExecuteAsync(InsertHeroRightHand);
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var store = new MySqlCharacterStore(factory);

        var characters = store.ListByAccount("alice");

        characters.Should().ContainSingle();
        var hero = characters[0];
        hero.ObjectId.Should().Be(1000);
        hero.Name.Should().Be("Hero");
        hero.Race.Should().Be(Race.DarkElf);
        hero.ClassId.Should().Be(31);
        hero.Level.Should().Be(3);
        hero.Exp.Should().Be(363);
        hero.Sp.Should().Be(7);
        hero.MaxHp.Should().Be(120);
        hero.CurrentHp.Should().Be(110);
        (hero.X, hero.Y, hero.Z).Should().Be((82512, 148649, -3495));
        hero.Title.Should().Be("Champion");
        hero.LastAccess.Should().Be(500);
        hero.Paperdoll.Should().ContainKey(Paperdoll.RightHand).WhoseValue.Should().Be(2369);
        hero.WeaponEnchant.Should().Be(3, "the enchant level of the worn weapon");
    }

    [SkippableFact]
    public async Task A_created_character_is_read_back_at_its_sandbox_point_and_its_name_is_taken_whatever_the_case()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var store = new MySqlCharacterStore(factory);

        store.NameExists("Newbie").Should().BeFalse();
        store.Create(new NewCharacter(
            ObjectId: 2000,
            AccountName: "alice",
            Name: "Newbie",
            Race: Race.Elf,
            ClassId: 10,
            Sex: 1,
            Face: 2,
            HairStyle: 3,
            HairColor: 1,
            Level: 1,
            MaxHp: 151,
            MaxMp: 73,
            MaxCp: 90,
            X: 82512,
            Y: 148649,
            Z: -3495,
            VitalityPoints: 20000,
            Title: string.Empty,
            CreateDate: new DateTime(2026, 10, 31),
            LastAccess: 1000,
            Items:
            [
                new NewItem(ObjectId: 2001, ItemId: 2369, Count: 1, Location: ItemLocation.Paperdoll, Slot: Paperdoll.RightHand),
                new NewItem(ObjectId: 2002, ItemId: 10, Count: 1, Location: ItemLocation.Inventory, Slot: 0),
            ]));

        store.NameExists("newbie").Should().BeTrue("the table's collation ignores case, as the reference's query does");
        store.ListItems(2000).Select(item => (item.ObjectId, item.ItemId, item.Location, item.Slot)).Should().Equal(
            (2001, 2369, ItemLocation.Paperdoll, Paperdoll.RightHand),
            (2002, 10, ItemLocation.Inventory, 0));
        var created = store.ListByAccount("alice").Single();
        created.ObjectId.Should().Be(2000);
        created.Name.Should().Be("Newbie");
        created.Race.Should().Be(Race.Elf);
        created.ClassId.Should().Be(10);
        created.BaseClassId.Should().Be(10, "a new character's base class is its class");
        created.Sex.Should().Be(1);
        created.Face.Should().Be(2);
        created.HairStyle.Should().Be(3);
        created.Level.Should().Be(1);
        created.MaxHp.Should().Be(151);
        created.CurrentHp.Should().Be(151, "a new character has full HP");
        created.MaxMp.Should().Be(73);
        created.CurrentMp.Should().Be(73, "and full MP");
        (created.X, created.Y, created.Z).Should().Be((82512, 148649, -3495));
        created.VitalityPoints.Should().Be(20000);
        created.Exp.Should().Be(0);
        created.LastAccess.Should().Be(1000);
        created.DeleteTime.Should().Be(0);
        created.AccessLevel.Should().Be(0);
    }

    [SkippableFact]
    public async Task Another_accounts_characters_are_not_listed()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await schema.ExecuteAsync(InsertHero);
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var store = new MySqlCharacterStore(factory);

        store.ListByAccount("bob").Should().BeEmpty();
    }

    [SkippableFact]
    public async Task A_deletion_time_is_stored_and_a_delete_removes_the_character_and_its_items()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await schema.ExecuteAsync(InsertHero);
        await schema.ExecuteAsync(InsertHeroRightHand);
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var store = new MySqlCharacterStore(factory);

        store.SetDeleteTime(1000, 1_900_000_000_000);
        store.ListByAccount("alice").Single().DeleteTime.Should().Be(1_900_000_000_000);

        store.Delete(1000);

        store.ListByAccount("alice").Should().BeEmpty();
        (await schema.ScalarAsync("SELECT COUNT(*) FROM items WHERE owner_id = 1000")).Should().Be(0);
    }

    [SkippableFact]
    public async Task A_warehouse_and_a_freight_are_read_and_written_without_touching_the_worn_items()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await schema.ExecuteAsync(InsertHero);
        await schema.ExecuteAsync(InsertHeroRightHand);
        await schema.ExecuteAsync("""
            INSERT INTO items (owner_id, object_id, item_id, count, enchant_level, loc, loc_data, time)
            VALUES (1000, 6001, 2369, 1, 2, 'WAREHOUSE', 0, 0), (1000, 6002, 10, 5, 0, 'FREIGHT', 0, 0)
            """);
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var store = new MySqlCharacterStore(factory);

        store.ListContainerItems(1000, ItemLocation.Warehouse).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new StoredItem(6001, 2369, 1, 2, ItemLocation.Warehouse, 0));
        store.ListContainerItems(1000, ItemLocation.Freight).Should().ContainSingle().Which.Count.Should().Be(5);

        store.SaveContainerItems(1000, ItemLocation.Warehouse, [new StoredItem(6003, 2369, 1, 4, ItemLocation.Warehouse, 0)]);

        store.ListContainerItems(1000, ItemLocation.Warehouse).Should().ContainSingle().Which.ObjectId.Should().Be(6003);
        store.ListContainerItems(1000, ItemLocation.Freight).Should().ContainSingle().Which.ObjectId.Should().Be(6002);
        store.ListItems(1000).Should().ContainSingle("the worn item is not touched by a container save");
    }

    [SkippableFact]
    public async Task Elemental_attributes_are_read_and_written_with_the_items_and_removed_with_them()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await schema.ExecuteAsync(InsertHero);
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var store = new MySqlCharacterStore(factory);

        store.SaveItems(1000, [new StoredItem(7001, 2369, 1, 0, ItemLocation.Inventory, 0, [new StoredElement(0, 20), new StoredElement(1, 6)])]);

        var loaded = store.ListItems(1000).Should().ContainSingle().Subject;
        loaded.Elements.Should().BeEquivalentTo([new StoredElement(0, 20), new StoredElement(1, 6)]);
        (await schema.ScalarAsync("SELECT COUNT(*) FROM item_elementals WHERE itemId = 7001")).Should().Be(2L);

        store.SaveItems(1000, [new StoredItem(7001, 2369, 1, 0, ItemLocation.Inventory, 0)]);

        (await schema.ScalarAsync("SELECT COUNT(*) FROM item_elementals WHERE itemId = 7001")).Should().Be(0L, "the item lost its attributes");

        store.SaveItems(1000, [new StoredItem(7002, 2369, 1, 0, ItemLocation.Inventory, 0, [new StoredElement(0, 25)])]);
        store.Delete(1000);

        (await schema.ScalarAsync("SELECT COUNT(*) FROM item_elementals")).Should().Be(0L, "the character's attributes leave with its items");
    }

    [SkippableFact]
    public async Task A_stored_servitor_is_saved_replaced_read_back_and_removed_for_its_owner()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var store = new MySqlCharacterStore(factory);

        store.FindSummon(1000).Should().BeNull("no servitor is stored yet");

        store.SaveSummon(1000, new StoredSummon(1111, 2155, 300, 1_200_000));
        store.FindSummon(1000).Should().Be(new StoredSummon(1111, 2155, 300, 1_200_000));

        store.SaveSummon(1000, new StoredSummon(1111, 10, 20, 30));
        store.FindSummon(1000).Should().Be(new StoredSummon(1111, 10, 20, 30), "a second save replaces the first");
        (await schema.ScalarAsync("SELECT COUNT(*) FROM character_summons WHERE ownerId = 1000")).Should().Be(1, "a character has one stored servitor");

        store.RemoveSummon(1000);
        store.FindSummon(1000).Should().BeNull();
    }

    [SkippableFact]
    public async Task Item_reuse_delays_are_saved_replaced_read_back_and_deleted_with_the_character()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var store = new MySqlCharacterStore(factory);

        store.ListItemReuse(1000).Should().BeEmpty("no delay is stored yet");

        store.SaveItemReuse(1000, [new StoredItemReuse(4394, 6001, 1500, 1_800_000_000_000)]);
        store.ListItemReuse(1000).Should().Equal([new StoredItemReuse(4394, 6001, 1500, 1_800_000_000_000)]);

        store.SaveItemReuse(1000, [new StoredItemReuse(4394, 6002, 3000, 1_800_000_003_000)]);
        store.ListItemReuse(1000).Should().Equal([new StoredItemReuse(4394, 6002, 3000, 1_800_000_003_000)], "a second save replaces the first");

        store.Delete(1000);
        store.ListItemReuse(1000).Should().BeEmpty("the rows of the character go with it");
    }

    [SkippableFact]
    public async Task Learned_skills_are_saved_replaced_read_back_and_deleted_with_the_character()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var store = new MySqlCharacterStore(factory);

        store.ListSkills(1000).Should().BeEmpty("no skill is stored yet");

        store.SaveSkills(1000, [new StoredSkill(239, 1), new StoredSkill(194, 1)]);
        store.ListSkills(1000).Should().Equal([new StoredSkill(194, 1), new StoredSkill(239, 1)], "the rows come back in the order of their ids");

        store.SaveSkills(1000, [new StoredSkill(239, 2)]);
        store.ListSkills(1000).Should().Equal([new StoredSkill(239, 2)], "a second save replaces the first");

        store.Delete(1000);
        store.ListSkills(1000).Should().BeEmpty("the rows of the character go with it");
    }
}
