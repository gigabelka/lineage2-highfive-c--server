using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Combat;
using L2.GameServer.Items;
using L2.GameServer.Items.Handlers;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>The use of a shot from the client charges it for the next attack and spends the number the weapon takes.</summary>
public sealed class ShotsHandlerTests
{
    private readonly WorldFixture _fixture = WorldFixture.Create();
    private readonly Shots _handler = new();

    [Fact]
    public void Using_a_soulshot_charges_it_and_spends_the_weapons_count()
    {
        var sword = new ItemTemplate(2369, "Sword", ItemKind.Weapon, BodyPart.RHand, Grade: ItemGrade.D, SoulShots: 2);
        var soulshot = new ItemTemplate(1463, "Soulshot D", ItemKind.EtcItem, BodyPart.None, Grade: ItemGrade.D, Stackable: true, Handler: "SoulShots");
        var player = Player(sword, soulshot, count: 5);
        player.Inventory.Equip(player.Inventory.Items[0]);

        _handler.OnItemUse(player, player.Inventory.Items[1], forceUse: false).Should().BeTrue();

        player.IsChargedShot(ShotType.SoulShot).Should().BeTrue();
        player.Inventory.GetItemCount(1463).Should().Be(3);
    }

    [Fact]
    public void The_handler_is_keyed_by_the_names_the_datapack_gives_the_shots()
    {
        _handler.Keys.Should().Contain(["SoulShots", "SpiritShot", "BlessedSpiritShot"]);
        _handler.Keys.Should().NotContain("FishShots", "the port has no fishing, so the fishing shot is not a handler");
    }

    private Player Player(ItemTemplate sword, ItemTemplate shot, long count) =>
        new(
            _fixture.Registry,
            CharacterRecords.Create(WorldFixture.NextObjectId(), "Shooter"),
            PlayerFixtures.FighterTemplate,
            PlayerFixtures.LevelUps,
            new PlayerInventory(
                [
                    new ItemInstance(WorldFixture.NextObjectId(), sword, 1, 0, ItemLocation.Inventory, 0),
                    new ItemInstance(WorldFixture.NextObjectId(), shot, count, 0, ItemLocation.Inventory, 1),
                ],
                () => WorldFixture.NextObjectId()));
}
