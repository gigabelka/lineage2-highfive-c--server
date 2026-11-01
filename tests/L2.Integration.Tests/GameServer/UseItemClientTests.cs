using FluentAssertions;
using L2.GameServer.Items;
using L2.Integration.Tests.GameServer.Support;
using static L2.Integration.Tests.GameServer.Support.GameSession;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The client's use of a potion over loopback sockets: the item's skill lands, the client is sent the inventory change and the new information, and a potion
/// whose item conditions do not hold for the character is refused before its handler runs.
/// </summary>
public sealed class UseItemClientTests
{
    private const int Potion = 6001;
    private const int RestrictedPotion = 6002;
    private const int PotionItemId = 1060;
    private const int RestrictedPotionItemId = 1061;

    [Fact]
    public async Task A_potion_lands_its_skill_and_the_client_sees_the_new_vitals()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Drinker"))
            .WithItems(1, new StoredItem(Potion, PotionItemId, 2, 0, ItemLocation.Inventory, 0));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);
        var player = game.World.FindPlayer(1)!;
        var before = player.CurrentHp;

        await client.SendAsync(ItemPackets.UseItem(Potion));

        var changes = ItemPackets.ReadInventoryUpdate(await client.ReceiveAsync());
        changes.Should().ContainSingle();
        changes[0].ItemId.Should().Be(PotionItemId);
        changes[0].Kind.Should().Be(2, "the stack went from two to one");
        changes[0].Count.Should().Be(1);

        await client.ReceiveAsync(); // the character's information, with the new vitals
        player.CurrentHp.Should().BeGreaterThan(before, "the potion's heal landed");
        player.Inventory.GetItemCount(PotionItemId).Should().Be(1);
    }

    [Fact]
    public async Task A_potion_whose_race_condition_fails_is_refused_and_not_spent()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Drinker"))
            .WithItems(1, new StoredItem(RestrictedPotion, RestrictedPotionItemId, 1, 0, ItemLocation.Inventory, 0));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);
        var player = game.World.FindPlayer(1)!;

        await client.SendAsync(ItemPackets.UseItem(RestrictedPotion));

        GamePackets.ReadNpcHtml(await client.ReceiveAsync()).Html.Should().Contain("You cannot use this item now.");
        player.Inventory.GetItemCount(RestrictedPotionItemId).Should().Be(1, "the potion is not spent");
    }
}
