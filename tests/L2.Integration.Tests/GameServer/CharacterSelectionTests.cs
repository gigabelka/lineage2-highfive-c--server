using FluentAssertions;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.Integration.Tests.GameServer.Support;
using L2.Integration.Tests.LoginServer.Support;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The character list over loopback sockets: the list after the play check, the creation screen, the selection and the deletion. The characters
/// are in memory and the datapack is the fixture, so nothing here needs the database.
/// </summary>
public sealed class CharacterSelectionTests
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(400);
    private const int SecondsPerDay = 86_400;

    [Fact]
    public async Task An_accepted_client_is_sent_its_characters_with_the_most_recent_login_active()
    {
        var store = new FakeCharacterStore(
            CharacterRows.Create(1, "Older", lastAccess: 100),
            CharacterRows.Create(2, "Newer", race: Race.DarkElf, classId: 31, lastAccess: 200));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);

        var list = await LogInAsync(game, client, "alice");

        list.Count.Should().Be(2);
        list.MaxCharacters.Should().Be(7, "CharMaxNumber");
        list.Characters.Select(character => character.Name).Should().Equal("Older", "Newer");
        list.Characters[0].Active.Should().BeFalse("the older character is not the active one");
        list.Characters[1].Active.Should().BeTrue("the character that logged in last is active");
        list.Characters[1].ClassId.Should().Be(31);
        list.Characters[1].BaseClassId.Should().Be(31);
        list.Characters[1].Race.Should().Be((int)Race.DarkElf);
    }

    [Fact]
    public async Task The_list_carries_each_characters_position_vitals_and_worn_items()
    {
        var worn = CharacterRows.Create(
            1,
            "Worn",
            paperdoll: new Dictionary<int, int> { [Paperdoll.RightHand] = 2369, [Paperdoll.Chest] = 425 }) with { WeaponEnchant = 3 };
        await using var game = GameStack.Start(characters: new FakeCharacterStore(worn));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);

        var character = (await LogInAsync(game, client, "alice")).Characters.Single();

        (character.X, character.Y, character.Z).Should().Be((82512, 148649, -3495));
        character.CurrentHp.Should().Be(90);
        character.CurrentMp.Should().Be(40);
        character.MaxHp.Should().Be(100);
        character.MaxMp.Should().Be(50);
        character.Progress.Should().Be(0, "no experience at level 1 is no progress into the level");
        character.WeaponEnchant.Should().Be(3);
        character.Paperdoll[7].Should().Be(2369, "the right hand is the eighth entry of the reference's order");
        character.Paperdoll[14].Should().Be(2369, "and the reference lists it again as the fifteenth");
        character.Paperdoll[10].Should().Be(425, "the chest is the eleventh entry");
        character.Paperdoll[8].Should().Be(0, "an empty slot is written as 0");
    }

    [Fact]
    public async Task A_character_with_a_pending_deletion_shows_the_seconds_left()
    {
        var deleteTime = DateTimeOffset.UtcNow.AddDays(1).ToUnixTimeMilliseconds();
        await using var game = GameStack.Start(characters: new FakeCharacterStore(CharacterRows.Create(1, "Leaving", deleteTime: deleteTime)));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);

        var character = (await LogInAsync(game, client, "alice")).Characters.Single();

        character.DeleteTimer.Should().BeInRange(SecondsPerDay - 60, SecondsPerDay, "the time left until the removal, in seconds");
    }

    [Fact]
    public async Task A_banned_character_shows_minus_one_and_selecting_it_closes_the_connection()
    {
        await using var game = GameStack.Start(characters: new FakeCharacterStore(CharacterRows.Create(1, "Banned", accessLevel: -1)));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        var list = await LogInAsync(game, client, "alice");

        list.Characters.Single().DeleteTimer.Should().Be(-1, "the reference shows -1 for a banned character");
        await client.SendAsync(CharacterPackets.CharacterSelect(0));

        (await client.ReceiveAsync())[0].Should().Be(CharacterPackets.ServerClose);
        (await client.TryReceiveAsync()).Should().BeNull("the connection closes after the reply");
    }

    [Fact]
    public async Task An_expired_deletion_is_removed_when_the_list_is_read()
    {
        var store = new FakeCharacterStore(
            CharacterRows.Create(1, "Expired", deleteTime: DateTimeOffset.UtcNow.AddMinutes(-5).ToUnixTimeMilliseconds()),
            CharacterRows.Create(2, "Kept"));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);

        var list = await LogInAsync(game, client, "alice");

        list.Characters.Select(character => character.Name).Should().Equal("Kept");
        store.Deleted.Should().Equal(1);
    }

    [Fact]
    public async Task A_failed_read_of_the_characters_disconnects_the_client_rather_than_showing_it_an_empty_list()
    {
        await using var game = GameStack.Start(characters: new FailingCharacterStore());
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await client.SendAsync(GamePackets.ProtocolVersion(273));
        GamePackets.ReadKeyReply(await client.ReceiveAsync());
        await client.SendAsync(GamePackets.AuthLogin("alice", 1, 2, 3, 4));
        await Wait.UntilAsync(() => game.Link.AuthRequests.Count == 1, "the play check to reach the login half");

        game.Link.Respond("alice", accepted: true);

        (await client.TryReceiveAsync()).Should().BeNull("the list could not be read, so the connection is closed");
    }

    [Fact]
    public async Task The_creation_screen_offers_the_nine_starting_classes_in_the_reference_order()
    {
        await using var game = GameStack.Start();
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await client.SendAsync(CharacterPackets.NewCharacter());
        var classes = CharacterPackets.ReadNewCharacterSuccess(await client.ReceiveAsync());

        classes.Select(starting => starting.ClassId).Should().Equal(0, 10, 18, 25, 31, 38, 44, 49, 53);
        classes.Select(starting => (Race)starting.Race).Should().Equal(
            Race.Human, Race.Human, Race.Elf, Race.Elf, Race.DarkElf, Race.DarkElf, Race.Orc, Race.Orc, Race.Dwarf);
        var darkFighter = classes.Single(starting => starting.ClassId == 31);
        (darkFighter.Strength, darkFighter.Dexterity, darkFighter.Constitution, darkFighter.Intelligence, darkFighter.Wittiness, darkFighter.Mentality)
            .Should().Be((41, 34, 32, 25, 12, 26), "the attributes of the template, in the order the client reads them");
    }

    [Fact]
    public async Task Selecting_a_character_sends_its_selection_and_then_waits_for_the_enter_world_packet()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Hero", race: Race.DarkElf, classId: 31, level: 2));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await client.SendAsync(CharacterPackets.CharacterSelect(0));
        CharacterPackets.ExpectSsqInfo(await client.ReceiveAsync());
        var selected = CharacterPackets.ReadCharacterSelected(await client.ReceiveAsync());

        selected.Name.Should().Be("Hero");
        selected.ObjectId.Should().Be(1);
        selected.SessionId.Should().Be(1, "the first play key of the play request");
        selected.ClassId.Should().Be(31);
        selected.Race.Should().Be((int)Race.DarkElf);
        selected.Level.Should().Be(2);
        (selected.Intelligence, selected.Strength, selected.Constitution, selected.Mentality, selected.Dexterity, selected.Wittiness)
            .Should().Be((25, 41, 32, 26, 34, 12), "the base attributes of the class template");
        selected.GameMinute.Should().Be(600, "the clock of the test is 10:00");

        await client.SendAsync(CharacterPackets.NewCharacter());
        await ExpectNothingAsync(client);
    }

    [Fact]
    public async Task Selecting_an_empty_slot_sends_nothing()
    {
        await using var game = GameStack.Start(characters: new FakeCharacterStore(CharacterRows.Create(1, "Only")));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await client.SendAsync(CharacterPackets.CharacterSelect(5));

        await ExpectNothingAsync(client);
    }

    [Fact]
    public async Task Deleting_with_a_delay_marks_the_character_and_sends_the_list_with_the_first_active()
    {
        var store = new FakeCharacterStore(
            CharacterRows.Create(1, "First", lastAccess: 0),
            CharacterRows.Create(2, "Second", lastAccess: 500));
        await using var game = GameStack.Start(characters: store, deleteAfterDays: 7);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await client.SendAsync(CharacterPackets.CharacterDelete(1));

        (await client.ReceiveAsync())[0].Should().Be(CharacterPackets.CharacterDeleteSuccess);
        var list = CharacterPackets.ReadCharacterList(await client.ReceiveAsync());
        list.Count.Should().Be(2, "the marked character stays until its time passes");
        list.Characters[0].Active.Should().BeTrue("after a delete the first character is the active one");
        list.Characters[1].DeleteTimer.Should().BeInRange(7 * SecondsPerDay - 60, 7 * SecondsPerDay);
        store.DeleteTimes.Should().ContainKey(2);
        store.Deleted.Should().BeEmpty();
    }

    [Fact]
    public async Task Deleting_with_no_delay_removes_the_character_at_once()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "First"), CharacterRows.Create(2, "Second"));
        await using var game = GameStack.Start(characters: store, deleteAfterDays: 0);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await client.SendAsync(CharacterPackets.CharacterDelete(1));

        (await client.ReceiveAsync())[0].Should().Be(CharacterPackets.CharacterDeleteSuccess);
        var list = CharacterPackets.ReadCharacterList(await client.ReceiveAsync());
        list.Characters.Select(character => character.Name).Should().Equal("First");
        store.Deleted.Should().Equal(2);
    }

    [Fact]
    public async Task Character_packets_before_the_protocol_check_are_ignored_and_the_connection_keeps_working()
    {
        await using var game = GameStack.Start();
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);

        await client.SendAsync(CharacterPackets.CharacterSelect(0));
        await client.SendAsync(GamePackets.ProtocolVersion(273));

        GamePackets.ReadKeyReply(await client.ReceiveAsync()).Result.Should().Be(1, "the packet before it was ignored, not answered");
    }

    [Fact]
    public async Task A_valid_creation_is_answered_with_CharCreateOk_and_the_new_character_can_be_selected()
    {
        var store = new FakeCharacterStore();
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await client.SendAsync(CharacterPackets.CharacterCreate("Newbie", classId: 0, female: false, hairStyle: 2, hairColor: 1, face: 1));
        CharacterPackets.ExpectCharCreateOk(await client.ReceiveAsync());

        var created = store.Created.Single();
        created.Name.Should().Be("Newbie");
        created.AccountName.Should().Be("alice");
        created.ObjectId.Should().BeInRange(100_000, 199_999, "an id the allocator hands out");
        created.Race.Should().Be(Race.Human, "the Fighter's race in the port's class table");
        created.Level.Should().Be(1);
        (created.MaxHp, created.MaxMp, created.MaxCp).Should().Be(
            (151, 73, 90),
            "the level-one gains of the Fighter (100, 50, 60), scaled by its CON 33 and MEN 30 as 1 + value / 64, rounded down");
        (created.X, created.Y, created.Z).Should().Be((82512, 148649, -3495), "the sandbox point, whatever the race");
        created.VitalityPoints.Should().Be(20_000, "the starting vitality, which is the maximum");
        created.Title.Should().BeEmpty("the starting title is off");

        await client.SendAsync(CharacterPackets.CharacterSelect(0));
        CharacterPackets.ExpectSsqInfo(await client.ReceiveAsync());
        var selected = CharacterPackets.ReadCharacterSelected(await client.ReceiveAsync());
        selected.Name.Should().Be("Newbie");
        selected.ObjectId.Should().Be(created.ObjectId);
        selected.Level.Should().Be(1);
        selected.CurrentHp.Should().Be(151, "a new character has full HP");
        selected.CurrentMp.Should().Be(73, "and full MP");
        (selected.X, selected.Y, selected.Z).Should().Be((82512, 148649, -3495));
    }

    [Fact]
    public async Task A_female_character_may_have_the_seventh_hair_style_and_is_written_as_female()
    {
        var store = new FakeCharacterStore();
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await client.SendAsync(CharacterPackets.CharacterCreate("Lady", classId: 0, female: true, hairStyle: 6, hairColor: 3, face: 2));

        CharacterPackets.ExpectCharCreateOk(await client.ReceiveAsync());
        store.Created.Single().Sex.Should().Be(1);
        store.Created.Single().HairStyle.Should().Be(6);
    }

    [Theory]
    [InlineData("", 0, 3)]
    [InlineData("ThisNameIsLongerThan16", 0, 3)]
    [InlineData("annouHero", 0, 4)]
    [InlineData("Bad Name", 0, 4)]
    [InlineData("Hero", 1, 0)]
    [InlineData("Hero", 999, 0)]
    public async Task A_refused_name_or_class_is_answered_with_the_reference_reason_and_writes_nothing(string name, int classId, int reason)
    {
        var store = new FakeCharacterStore();
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await client.SendAsync(CharacterPackets.CharacterCreate(name, classId, female: false, hairStyle: 2, hairColor: 1, face: 1));

        CharacterPackets.ReadCharCreateFail(await client.ReceiveAsync()).Should().Be(reason);
        store.Created.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, 5, 1, 1)]
    [InlineData(false, 2, 4, 1)]
    [InlineData(true, 2, 1, 3)]
    [InlineData(false, 2, 1, -1)]
    public async Task An_appearance_outside_the_creation_screen_is_refused_as_a_failed_creation(bool female, int hairStyle, int hairColor, int face)
    {
        var store = new FakeCharacterStore();
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await client.SendAsync(CharacterPackets.CharacterCreate("Hero", classId: 0, female, hairStyle, hairColor, face));

        CharacterPackets.ReadCharCreateFail(await client.ReceiveAsync()).Should().Be(0, "the reference's creation failed reason");
        store.Created.Should().BeEmpty();
    }

    [Fact]
    public async Task A_name_taken_in_any_case_is_refused_with_the_name_already_exists_reason()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Taken"));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await client.SendAsync(CharacterPackets.CharacterCreate("taken", classId: 0, female: false, hairStyle: 2, hairColor: 1, face: 1));

        CharacterPackets.ReadCharCreateFail(await client.ReceiveAsync()).Should().Be(2);
        store.Created.Should().BeEmpty();
    }

    [Fact]
    public async Task A_full_account_is_refused_with_the_too_many_characters_reason()
    {
        var full = Enumerable.Range(1, 7).Select(id => CharacterRows.Create(id, $"Char{id}")).ToArray();
        var store = new FakeCharacterStore(full);
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await client.SendAsync(CharacterPackets.CharacterCreate("Eighth", classId: 0, female: false, hairStyle: 2, hairColor: 1, face: 1));

        CharacterPackets.ReadCharCreateFail(await client.ReceiveAsync()).Should().Be(1);
        store.Created.Should().BeEmpty();
    }

    [Fact]
    public async Task A_creation_before_the_play_check_is_ignored()
    {
        var store = new FakeCharacterStore();
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);

        await client.SendAsync(CharacterPackets.CharacterCreate("Early", classId: 0, female: false, hairStyle: 2, hairColor: 1, face: 1));

        await ExpectNothingAsync(client);
        store.Created.Should().BeEmpty();
    }

    /// <summary>Runs the protocol check and the play request, and returns the character list the server sends after the login half accepts it.</summary>
    private static async Task<CharacterPackets.CharacterList> LogInAsync(GameStack game, GameClientSimulator client, string account)
    {
        await client.SendAsync(GamePackets.ProtocolVersion(273));
        GamePackets.ReadKeyReply(await client.ReceiveAsync());
        await client.SendAsync(GamePackets.AuthLogin(account, 1, 2, 3, 4));
        await Wait.UntilAsync(() => game.Link.AuthRequests.Count == 1, "the play check to reach the login half");
        game.Link.Respond(account, accepted: true);
        return CharacterPackets.ReadCharacterList(await client.ReceiveAsync());
    }

    private static async Task ExpectNothingAsync(GameClientSimulator client)
    {
        var exception = await Record.ExceptionAsync(() => client.ReceiveAsync(Quiet));

        exception.Should().BeOfType<TimeoutException>("the server answers nothing");
    }
}
