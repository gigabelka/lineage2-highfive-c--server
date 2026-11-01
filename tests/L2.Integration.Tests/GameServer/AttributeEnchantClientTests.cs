using FluentAssertions;
using L2.GameServer.Items;
using L2.Integration.Tests.GameServer.Support;
using static L2.Integration.Tests.GameServer.Support.GameSession;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The client's attribute enchant over loopback sockets: using an elemental stone asks the client to choose the item, the answer is answered with the power
/// the attempt added, and the stone is spent. The cancel packet of the scroll enchant answers with the error result.
/// </summary>
public sealed class AttributeEnchantClientTests
{
    private const int Sword = 5001;
    private const int Stone = 5002;
    private const int Scroll = 5003;
    private const int SwordItemId = 69;
    private const int StoneItemId = 9546;
    private const int ScrollItemId = 955;

    [Fact]
    public async Task A_stone_opens_the_item_choice_and_the_attempt_reports_its_power()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Enchanter"))
            .WithItems(
                1,
                new StoredItem(Sword, SwordItemId, 1, 0, ItemLocation.Inventory, 0),
                new StoredItem(Stone, StoneItemId, 5, 0, ItemLocation.Inventory, 1));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(ItemPackets.UseItem(Stone));

        var (itemId, elements, maxLevel) = ItemPackets.ReadChooseInventoryAttributeItem(await client.ReceiveAsync());
        itemId.Should().Be(StoneItemId);
        elements.Should().Equal([1, 0, 0, 0, 0, 0], "the stone is a fire stone");
        maxLevel.Should().Be(3, "a stone reaches level three");

        await client.SendAsync(ItemPackets.RequestEnchantItemAttribute(Sword));

        var line = GamePackets.ReadNpcHtml(await client.ReceiveAsync()).Html;
        (line.Contains("Fire", StringComparison.Ordinal) || line.Contains(AttributeEnchant.FailedMessage, StringComparison.Ordinal))
            .Should().BeTrue("the line tells the element that was added or the failure of the roll");
        ItemPackets.ReadInventoryUpdate(await client.ReceiveAsync()).Should().NotBeEmpty();
        ItemPackets.ReadAttributeEnchantResult(await client.ReceiveAsync()).Should().Be(20, "the first stone adds twenty");
        var player = game.World.FindPlayer(1)!;
        player.Inventory.FindByObjectId(Stone)!.Count.Should().Be(4, "the stone is spent");
    }

    [Fact]
    public async Task A_cancelled_scroll_enchant_answers_with_the_error_result()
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

        await client.SendAsync(ItemPackets.CancelEnchantItem());

        var (result, _, _) = ItemPackets.ReadEnchantResult(await client.ReceiveAsync());
        result.Should().Be((int)EnchantResultCode.Error);
        game.World.FindPlayer(1)!.ActiveEnchantItemId.Should().Be(0, "the scroll is cleared");
    }
}
