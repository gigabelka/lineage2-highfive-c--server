using FluentAssertions;
using L2.GameServer.Characters;
using L2.GameServer.Items;
using L2.GameServer.Items.Handlers;
using L2.Integration.Tests.GameServer.Support;
using static L2.Integration.Tests.GameServer.Support.GameSession;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The client's enchant path over loopback sockets: using a scroll asks the client to choose the target, choosing the target is answered with its object id,
/// and a request that comes before the reference's two-second delay is refused with the error result and spends nothing.
/// </summary>
public sealed class EnchantClientTests
{
    private const int Sword = 5001;
    private const int Scroll = 5002;
    private const int SwordItemId = 69;
    private const int ScrollItemId = 955;

    [Fact]
    public async Task A_scroll_starts_the_enchant_and_a_request_before_the_delay_is_refused()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Enchanter"))
            .WithItems(1, new StoredItem(Sword, SwordItemId, 1, 0, ItemLocation.Inventory, 0), new StoredItem(Scroll, ScrollItemId, 5, 0, ItemLocation.Inventory, 1));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(ItemPackets.UseItem(Scroll));

        ItemPackets.ReadChooseInventoryItem(await client.ReceiveAsync()).Should().Be(ScrollItemId, "the client is told which scroll it used");
        GamePackets.ReadNpcHtml(await client.ReceiveAsync()).Html.Should().Contain(EnchantScrolls.SelectItemMessage);

        await client.SendAsync(ItemPackets.TryPutEnchantTarget(Sword));

        ItemPackets.ReadPutEnchantTargetResult(await client.ReceiveAsync()).Should().Be(Sword, "the scroll fits the sword");

        await client.SendAsync(ItemPackets.RequestEnchantItem(Sword));

        GamePackets.ReadNpcHtml(await client.ReceiveAsync()).Html.Should().Contain(EnchantAttempt.TooSoonMessage);
        var (result, crystal, count) = ItemPackets.ReadEnchantResult(await client.ReceiveAsync());
        result.Should().Be((int)EnchantResultCode.Error);
        (crystal, count).Should().Be((0, 0L), "the port gives no crystals");
        var player = game.World.FindPlayer(1)!;
        player.Inventory.FindByObjectId(Scroll)!.Count.Should().Be(5, "the scroll is not spent on a refusal");
        player.Inventory.FindByObjectId(Sword)!.EnchantLevel.Should().Be(0);
    }

    [Fact]
    public async Task A_restart_while_a_scroll_is_active_is_refused()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Enchanter"))
            .WithItems(1, new StoredItem(Scroll, ScrollItemId, 5, 0, ItemLocation.Inventory, 0));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);
        await client.SendAsync(ItemPackets.UseItem(Scroll));
        ItemPackets.ReadChooseInventoryItem(await client.ReceiveAsync());
        await client.ReceiveAsync(); // the line that asks for the target

        await client.SendAsync(CharacterPackets.RequestRestart());

        CharacterPackets.ReadRestartResponse(await client.ReceiveAsync()).Should().BeFalse("the reference refuses a restart while a scroll is active");
        game.World.FindPlayer(1).Should().NotBeNull("the character stays in the world");
    }

    [Fact]
    public async Task A_scroll_that_does_not_fit_the_item_answers_zero_and_clears_the_enchant()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Enchanter"))
            .WithItems(1, new StoredItem(Sword, SwordItemId, 1, 0, ItemLocation.Inventory, 0), new StoredItem(Scroll, ScrollItemId, 5, 0, ItemLocation.Inventory, 1));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(ItemPackets.UseItem(Scroll));
        ItemPackets.ReadChooseInventoryItem(await client.ReceiveAsync());
        await client.ReceiveAsync(); // the line that asks for the target

        // The scroll itself is not an item it can enchant: the reference answers zero and clears the state.
        await client.SendAsync(ItemPackets.TryPutEnchantTarget(Scroll));

        GamePackets.ReadNpcHtml(await client.ReceiveAsync()).Html.Should().Contain(EnchantAttempt.InappropriateMessage);
        ItemPackets.ReadPutEnchantTargetResult(await client.ReceiveAsync()).Should().Be(0);
    }
}
