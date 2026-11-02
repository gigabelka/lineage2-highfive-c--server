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
    private const int Calculator = 6003;
    private const int Dice = 6004;
    private const int PotionItemId = 1060;
    private const int RestrictedPotionItemId = 1061;
    private const int CalculatorItemId = 4393;
    private const int DiceItemId = 4232;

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

    [Fact]
    public async Task The_calculator_item_asks_the_client_to_open_it_and_is_not_spent()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Counter"))
            .WithItems(1, new StoredItem(Calculator, CalculatorItemId, 1, 0, ItemLocation.Inventory, 0));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);
        var player = game.World.FindPlayer(1)!;

        await client.SendAsync(ItemPackets.UseItem(Calculator));

        ItemPackets.ReadShowCalculator(await client.ReceiveAsync()).Should().Be(CalculatorItemId);
        player.Inventory.GetItemCount(CalculatorItemId).Should().Be(1, "the calculator is not spent");
    }

    [Fact]
    public async Task A_dice_throw_shows_the_die_and_tells_the_roller_the_number()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Gambler"))
            .WithItems(1, new StoredItem(Dice, DiceItemId, 1, 0, ItemLocation.Inventory, 0));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);
        var player = game.World.FindPlayer(1)!;

        await client.SendAsync(ItemPackets.UseItem(Dice));

        var roll = ItemPackets.ReadDice(await client.ReceiveAsync());
        roll.ObjectId.Should().Be(player.ObjectId);
        roll.ItemId.Should().Be(DiceItemId);
        roll.Number.Should().BeInRange(1, 6);
        roll.X.Should().Be(player.X + 40, "the die lands forty units in front of the character, whose heading is zero");
        roll.Y.Should().Be(player.Y);
        roll.Z.Should().Be(player.Z);
        GamePackets.ReadNpcHtml(await client.ReceiveAsync()).Html.Should().Contain($"{player.Name} has rolled a {roll.Number}.");
        player.Inventory.GetItemCount(DiceItemId).Should().Be(1, "the dice are not spent");
    }
}
