using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Characters;

/// <summary>
/// What a character writes back when it leaves the world: its place and vitals, and the level, experience, skill points, access level and item enchant
/// level the administrative commands can change.
/// </summary>
public sealed class CharacterLoaderSaveTests
{
    [Fact]
    public void Saving_a_character_writes_its_level_experience_skill_points_and_access_level()
    {
        var fixture = WorldFixture.Create();
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Admin", account: "account");
        var store = new RecordingCharacterStore(record);
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);
        var player = new Player(fixture.Registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([], WorldFixture.NextObjectId));
        player.SetLevel(2);
        player.Exp = 68;
        player.Sp = 7;
        player.AccessLevel = 100;

        loader.Save(player);

        var saved = store.Saved.Should().ContainSingle().Which;
        saved.Level.Should().Be(2);
        saved.Exp.Should().Be(68);
        saved.Sp.Should().Be(7);
        saved.AccessLevel.Should().Be(100);
    }

    [Fact]
    public void Saving_a_character_writes_the_enchant_level_of_an_item()
    {
        var fixture = WorldFixture.Create();
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Admin", account: "account");
        var store = new RecordingCharacterStore(record);
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);
        var sword = new ItemInstance(
            9001,
            TestDatapack.Shared.Items.Find(2369)!,
            1,
            12,
            ItemLocation.Inventory,
            0);
        var player = new Player(fixture.Registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([sword]));

        loader.Save(player);

        store.ListItems(record.ObjectId).Should().ContainSingle().Which.EnchantLevel.Should().Be(12);
    }
}
