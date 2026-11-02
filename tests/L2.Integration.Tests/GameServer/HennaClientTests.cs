using FluentAssertions;
using L2.GameServer.Characters;
using L2.GameServer.Clients;
using L2.GameServer.Items;
using L2.Integration.Tests.GameServer.Support;
using L2.Integration.Tests.LoginServer.Support;
using static L2.Integration.Tests.GameServer.Support.GameSession;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The henna window over loopback sockets: a first-profession character draws the reference's first henna, the dyes and the fee are spent, the attributes
/// change in the henna info and the character's own info, and the removal gives the dyes back and takes the fee. The character is the Human Wizard (class
/// 11) because a base class has no henna slot.
/// </summary>
public sealed class HennaClientTests
{
    private const int Adena = 5001;
    private const int Dye = 5002;
    private const int AdenaItemId = 57;
    private const int DyeItemId = 4445;
    private const int HennaDyeId = 1;

    [Fact]
    public async Task Drawing_a_henna_spends_the_dyes_and_the_fee_and_changes_the_attributes()
    {
        var store = Store();
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(ItemPackets.RequestHennaEquip(HennaDyeId));

        var changes = ItemPackets.ReadInventoryUpdate(await client.ReceiveAsync());
        changes.Should().Contain(change => change.ObjectId == Dye && change.Kind == 3, "the ten dyes are spent and their stack leaves the inventory");
        changes.Should().Contain(change => change.ObjectId == Adena && change.ItemId == AdenaItemId && change.Count == 63_000);
        var info = WorldPackets.ReadHennaInfo(await client.ReceiveAsync());
        info.Slots.Should().Be(3);
        info.DyeIds.Should().Equal(HennaDyeId);
        info.Strength.Should().Be(1);
        ((sbyte)info.Constitution).Should().Be(-3);
        var userInfo = WorldPackets.ReadUserInfo(await client.ReceiveAsync());
        (userInfo.Strength, userInfo.Constitution).Should().Be((41, 30), "the henna adds one strength and takes three constitution");
        GamePackets.ReadNpcHtml(await client.ReceiveAsync()).Html.Should().Contain(GameClient.HennaAddedMessage);

        var player = game.World.FindPlayer(1)!;
        player.HennaSlots[0]!.DyeId.Should().Be(HennaDyeId);
        player.Adena.Should().Be(63_000);
        player.Inventory.GetItemCount(DyeItemId).Should().Be(0);

        await client.DisposeAsync();
        await Wait.UntilAsync(() => store.ListHennas(1).Count == 1, "the henna to be written when the character leaves");
        store.ListHennas(1).Should().Equal(new StoredHenna(1, HennaDyeId));
    }

    [Fact]
    public async Task Removing_a_worn_henna_gives_the_dyes_back_and_takes_the_fee()
    {
        var store = Store().WithHennas(1, new StoredHenna(1, HennaDyeId));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await SelectAsync(client, slot: 0);
        await client.SendAsync(WorldPackets.EnterWorld());
        var entered = WorldPackets.ReadUserInfo(await client.ReceiveAsync());
        WorldPackets.ReadItemList(await client.ReceiveAsync(), out _);
        var hennaInfo = WorldPackets.ReadHennaInfo(await client.ReceiveAsync());
        WorldPackets.ReadSkillList(await client.ReceiveAsync());
        entered.Strength.Should().Be(41, "the stored henna is applied when the character is loaded");
        entered.Constitution.Should().Be(30);
        hennaInfo.DyeIds.Should().Equal(HennaDyeId);

        await client.SendAsync(ItemPackets.RequestHennaRemove(HennaDyeId));

        var changes = ItemPackets.ReadInventoryUpdate(await client.ReceiveAsync());
        changes.Should().Contain(change => change.ObjectId == Dye && change.Kind == 2 && change.Count == 15, "five dyes come back onto the ten the character carries");
        changes.Should().Contain(change => change.ObjectId == Adena && change.Count == 92_600, "the removal costs 7,400 Adena");
        WorldPackets.ReadHennaInfo(await client.ReceiveAsync()).DyeIds.Should().BeEmpty();
        var userInfo = WorldPackets.ReadUserInfo(await client.ReceiveAsync());
        (userInfo.Strength, userInfo.Constitution).Should().Be((40, 33));
        GamePackets.ReadNpcHtml(await client.ReceiveAsync()).Html.Should().Contain(GameClient.HennaDeletedMessage);
        game.World.FindPlayer(1)!.Adena.Should().Be(92_600);
    }

    [Fact]
    public async Task The_window_lists_only_the_hennas_whose_dye_is_carried()
    {
        await using var game = GameStack.Start(characters: Store());
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(ItemPackets.RequestHennaItemList());

        var (adena, slots, entries) = ItemPackets.ReadHennaEquipList(await client.ReceiveAsync());
        adena.Should().Be(100_000);
        slots.Should().Be(3);
        entries.Should().ContainSingle().Which.Should().Be(new ItemPackets.HennaEquipEntry(HennaDyeId, DyeItemId, 10, 37_000, 1));
    }

    private static FakeCharacterStore Store() =>
        new FakeCharacterStore(CharacterRows.Create(1, "Symbol", classId: 11)).WithItems(
            1,
            new StoredItem(Adena, AdenaItemId, 100_000, 0, ItemLocation.Inventory, 0),
            new StoredItem(Dye, DyeItemId, 10, 0, ItemLocation.Inventory, 1));
}
