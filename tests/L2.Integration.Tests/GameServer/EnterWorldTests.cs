using FluentAssertions;
using L2.GameServer.Characters;
using L2.GameServer.Items;
using L2.Integration.Tests.GameServer.Support;
using L2.Integration.Tests.LoginServer.Support;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The enter-world sequence over loopback sockets: the selected character is loaded with its items, placed at the point it left the world at, sent its
/// info and its items, and saved when it leaves. The characters are in memory and the datapack is the fixture, so nothing here needs the database.
/// </summary>
public sealed class EnterWorldTests
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(400);

    [Fact]
    public async Task A_selected_character_enters_the_world_at_its_saved_point_with_its_info_and_its_items()
    {
        var saved = CharacterRows.Create(1, "Worn") with { X = 1000, Y = 2000, Z = -100 };
        var store = new FakeCharacterStore(saved).WithItems(
            1,
            new StoredItem(5001, 2369, 1, 0, ItemLocation.Paperdoll, Paperdoll.RightHand),
            new StoredItem(5002, 10, 1, 0, ItemLocation.Inventory, 0));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        var (info, items) = await EnterAsync(client, slot: 0);

        info.ObjectId.Should().Be(1);
        info.Name.Should().Be("Worn");
        (info.X, info.Y, info.Z).Should().Be((1000, 2000, -100), "the point the character left the world at");
        info.Level.Should().Be(1);
        info.MaxHp.Should().Be(100);
        info.CurrentHp.Should().Be(90);
        info.MaxMp.Should().Be(50);
        info.CurrentMp.Should().Be(40);
        info.MaxCp.Should().Be(60);
        info.CurrentCp.Should().Be(60);
        info.ClassId.Should().Be(0);
        info.WeaponFlag.Should().Be(40, "a weapon is worn");
        info.PaperdollObjectIds[7].Should().Be(5001, "the right hand is the eighth entry of the reference's order");
        info.PaperdollObjectIds[14].Should().Be(5001, "and the reference lists it again as the fifteenth");
        info.PaperdollItemIds[7].Should().Be(2369);
        (info.Strength, info.Dexterity, info.Constitution, info.Intelligence, info.Wittiness, info.Mentality)
            .Should().Be((40, 30, 33, 21, 11, 30), "the base attributes of the template");
        (info.WalkSpeed, info.RunSpeed).Should().Be((85, 122), "the walk and run speeds of the template");
        (info.CollisionRadius, info.CollisionHeight).Should().Be((7.5, 24), "the male collision of the template");
        info.InventoryLimit.Should().Be(80, "a character that is not a dwarf");
        info.NameColor.Should().Be(0xFFFFFF);
        info.TitleColor.Should().Be(0xECF9A2);
        info.Running.Should().Be(0, "a character starts walking");
        info.AttackElement.Should().Be(-2, "no element");

        items.Select(item => (item.ObjectId, item.ItemId, item.Location, item.Count, item.Equipped, item.BodyPart))
            .Should().Equal((5001, 2369, 5, 1L, true, 0x80), (5002, 10, 0, 1L, false, 0x80));
        items.Select(item => (item.Mana, item.Time)).Should().AllBeEquivalentTo((-1, -9999), "a new item has no mana and no time limit");
        game.World.FindPlayer(1).Should().NotBeNull("the character is in the world");
    }

    [Fact]
    public async Task A_character_that_leaves_the_world_is_removed_from_it_and_its_place_and_vitals_are_saved()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn") with { X = 1000, Y = 2000, Z = -100 });
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.DisposeAsync();

        await Wait.UntilAsync(() => game.World.FindPlayer(1) is null && store.Saved.Count == 1, "the character to leave the world and be saved");
        store.Saved.Single().Should().Be(new CharacterState(1, 1000, 2000, -100, CurrentHp: 90, CurrentMp: 40, CurrentCp: 60));
    }

    [Fact]
    public async Task An_enter_world_before_a_selection_is_ignored()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn"));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await client.SendAsync(WorldPackets.EnterWorld());

        var exception = await Record.ExceptionAsync(() => client.ReceiveAsync(Quiet));
        exception.Should().BeOfType<TimeoutException>("the server answers nothing");
        game.World.FindPlayer(1).Should().BeNull();
    }

    [Fact]
    public async Task A_character_with_an_item_the_datapack_does_not_hold_is_not_entered_and_the_client_is_disconnected()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn"))
            .WithItems(1, new StoredItem(5001, 999_999, 1, 0, ItemLocation.Inventory, 0));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await SelectAsync(client, slot: 0);

        await client.SendAsync(WorldPackets.EnterWorld());

        (await client.TryReceiveAsync()).Should().BeNull("the server closes the connection");
        game.World.FindPlayer(1).Should().BeNull();
    }

    [Fact]
    public async Task A_failed_read_of_the_items_disconnects_the_client_rather_than_entering_it_without_them()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn"));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await SelectAsync(client, slot: 0);
        store.FailItemReads = true;

        await client.SendAsync(WorldPackets.EnterWorld());

        (await client.TryReceiveAsync()).Should().BeNull("the server closes the connection");
        game.World.FindPlayer(1).Should().BeNull();
    }

    [Fact]
    public async Task A_new_character_enters_the_world_with_its_starting_equipment_and_the_starting_stats()
    {
        var store = new FakeCharacterStore();
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await client.SendAsync(CharacterPackets.CharacterCreate("Newbie", classId: 0, female: false, hairStyle: 1, hairColor: 1, face: 1));
        CharacterPackets.ExpectCharCreateOk(await client.ReceiveAsync());

        var (info, items) = await EnterAsync(client, slot: 0);

        info.Name.Should().Be("Newbie");
        (info.X, info.Y, info.Z).Should().Be((82512, 148649, -3495), "the sandbox point");
        info.MaxHp.Should().Be(151, "100 HP at level one, times the bonus of CON 33");
        info.CurrentHp.Should().Be(151, "a new character has full HP");
        info.MaxMp.Should().Be(73, "50 MP at level one, times the bonus of MEN 30");
        info.MaxCp.Should().Be(90, "60 CP at level one, times the bonus of CON 33");
        info.CurrentCp.Should().Be(0, "a new character has no CP");
        info.WeaponFlag.Should().Be(40);
        items.Select(item => (item.ItemId, item.Location, item.Equipped)).Should().Equal(
            (2369, 5, true),
            (10, 0, false),
            (1146, 6, true),
            (1147, 11, true),
            (5588, 1, false));
        items.Select(item => item.BodyPart).Should().Equal(0x80, 0x80, 0x400, 0x800, 0);
        // Weapons, then armour, then an etc item that is not money.
        items.Select(item => item.Type2).Should().Equal(0, 0, 1, 1, 5);
    }

    [Fact]
    public async Task A_dead_character_is_told_so_and_returns_to_the_village_at_the_sandbox_point_with_65_per_cent_of_its_hp()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn") with { X = 1000, Y = 2000, Z = -100 });
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        game.World.FindPlayer(1)!.Die();
        (await ReadDieAsync(client)).Should().Be((1, true), "the character may teleport");

        await client.SendAsync(WorldPackets.RequestRestartPoint(0));
        WorldPackets.ReadTeleportToLocation(await client.ReceiveAsync()).Should().Be((1, 82512, 148649, -3495, 0));
        WorldPackets.ReadRevive(await client.ReceiveAsync()).Should().Be(1);
        var player = game.World.FindPlayer(1)!;
        player.IsDead.Should().BeFalse();
        player.CurrentHp.Should().Be(65, "65 per cent of the 100 maximum HP, as RespawnRestoreHP gives");
        player.CurrentMp.Should().Be(40, "RespawnRestoreMP is zero, so the MP is kept");
        player.CurrentCp.Should().Be(60, "RespawnRestoreCP is zero, so the CP is kept");
        (player.X, player.Y, player.Z).Should().Be((82512, 148649, -3495), "the sandbox point");
    }

    [Fact]
    public async Task A_restart_request_from_a_character_that_is_alive_is_ignored()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn") with { X = 1000, Y = 2000, Z = -100 });
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);

        await client.SendAsync(WorldPackets.RequestRestartPoint(0));

        await ExpectNothingAsync(client);
        var player = game.World.FindPlayer(1)!;
        (player.X, player.Y, player.Z).Should().Be((1000, 2000, -100), "the character did not move");
    }

    [Fact]
    public async Task A_restart_to_a_point_the_sandbox_does_not_offer_is_refused_and_the_character_stays_dead()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn"));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await EnterAsync(client, slot: 0);
        game.World.FindPlayer(1)!.Die();
        await ReadDieAsync(client);

        await client.SendAsync(WorldPackets.RequestRestartPoint(1));

        await ExpectNothingAsync(client);
        game.World.FindPlayer(1)!.IsDead.Should().BeTrue("a clan hall is not offered, so the character is still dead");
    }

    [Fact]
    public async Task A_character_that_enters_with_no_hp_is_sent_its_death_after_its_items()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Worn") with { CurrentHp = 0 });
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await SelectAsync(client, slot: 0);
        await client.SendAsync(WorldPackets.EnterWorld());
        WorldPackets.ReadUserInfo(await client.ReceiveAsync());
        WorldPackets.ReadItemList(await client.ReceiveAsync(), out _);

        (await ReadDieAsync(client)).Should().Be((1, true));
        game.World.FindPlayer(1)!.IsDead.Should().BeTrue();
    }

    private static async Task<(int ObjectId, bool CanTeleport)> ReadDieAsync(GameClientSimulator client) =>
        WorldPackets.ReadDie(await client.ReceiveAsync());

    private static async Task ExpectNothingAsync(GameClientSimulator client)
    {
        var exception = await Record.ExceptionAsync(() => client.ReceiveAsync(Quiet));
        exception.Should().BeOfType<TimeoutException>("the server answers nothing");
    }

    /// <summary>Runs the protocol check and the play request, and reads the character list the server sends after the login half accepts it.</summary>
    private static async Task LogInAsync(GameStack game, GameClientSimulator client, string account)
    {
        await client.SendAsync(GamePackets.ProtocolVersion(273));
        GamePackets.ReadKeyReply(await client.ReceiveAsync());
        await client.SendAsync(GamePackets.AuthLogin(account, 1, 2, 3, 4));
        await Wait.UntilAsync(() => game.Link.AuthRequests.Count == 1, "the play check to reach the login half");
        game.Link.Respond(account, accepted: true);
        CharacterPackets.ReadCharacterList(await client.ReceiveAsync());
    }

    /// <summary>Selects the character in a slot. The server answers with the state packet and the selected character.</summary>
    private static async Task SelectAsync(GameClientSimulator client, int slot)
    {
        await client.SendAsync(CharacterPackets.CharacterSelect(slot));
        CharacterPackets.ExpectSsqInfo(await client.ReceiveAsync());
        CharacterPackets.ReadCharacterSelected(await client.ReceiveAsync());
    }

    /// <summary>Selects the character in a slot and enters the world with it. Returns the info and the items the server sends.</summary>
    private static async Task<(WorldPackets.UserInfo Info, IReadOnlyList<WorldPackets.ItemEntry> Items)> EnterAsync(GameClientSimulator client, int slot)
    {
        await SelectAsync(client, slot);
        await client.SendAsync(WorldPackets.EnterWorld());
        var info = WorldPackets.ReadUserInfo(await client.ReceiveAsync());
        var items = WorldPackets.ReadItemList(await client.ReceiveAsync(), out _);
        return (info, items);
    }
}
