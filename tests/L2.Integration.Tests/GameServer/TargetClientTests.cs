using System.Xml.Linq;
using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.World;
using L2.Integration.Tests.GameServer.Support;
using L2.Integration.Tests.LoginServer.Support;
using static L2.Integration.Tests.GameServer.Support.GameSession;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The client's clicks and target requests over loopback sockets: a click on a monster in view selects it, and the client is shown the correction of the
/// position, the selection with its colour, the HP of the monster and the end of the click; a request to drop the target is answered with its removal.
/// A click on an object the character does not see is refused.
/// </summary>
public sealed class TargetClientTests
{
    private const byte NpcInfoOpcode = 0x0C;
    private const int CharacterObjectId = 1;
    private const int MonsterTemplateId = 20583;
    private const int MonsterObjectId = 900_001;
    private const int MonsterOffsetX = 200;
    private const int UnknownObjectId = 900_999;

    [Fact]
    public async Task A_click_selects_a_monster_in_view_and_a_request_drops_the_selection()
    {
        await using var game = GameStack.Start(characters: new FakeCharacterStore(CharacterRows.Create(CharacterObjectId, "Targeting")));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await SelectAsync(client, slot: 0);
        await client.SendAsync(WorldPackets.EnterWorld());
        var entered = WorldPackets.ReadUserInfo(await client.ReceiveAsync());
        WorldPackets.ReadItemList(await client.ReceiveAsync(), out _);
        WorldPackets.ReadHennaInfo(await client.ReceiveAsync());
        WorldPackets.ReadSkillList(await client.ReceiveAsync());
        var template = MonsterTemplate();
        var monster = new TargetMonster(game.World, MonsterObjectId, template);
        var player = game.World.FindPlayer(CharacterObjectId)!;

        monster.SpawnMe(entered.X + MonsterOffsetX, entered.Y, entered.Z);
        (await client.ReceiveAsync())[0].Should().Be(NpcInfoOpcode, "the character is shown the monster that came into view");

        await client.SendAsync(TargetPackets.Click(MonsterObjectId, actionId: 0));

        (await client.ReceiveAsync())[0].Should().Be(TargetPackets.ValidateLocationOpcode);
        var selected = TargetPackets.ReadMyTargetSelected(await client.ReceiveAsync());
        selected.Should().Be((MonsterObjectId, player.Level - monster.Level));
        var status = TargetPackets.ReadStatusUpdate(await client.ReceiveAsync());
        status.Should().Be((MonsterObjectId, monster.MaxHp, (int)monster.CurrentHp));
        (await client.ReceiveAsync())[0].Should().Be(TargetPackets.ActionFailedOpcode, "the click is answered at its end");
        player.Target.Should().BeSameAs(monster);

        await client.SendAsync(TargetPackets.RequestTargetCanceld(0));

        TargetPackets.ReadTargetUnselected(await client.ReceiveAsync()).Should().Be(CharacterObjectId);
        player.Target.Should().BeNull();
    }

    [Fact]
    public async Task A_click_on_an_object_the_character_does_not_see_is_refused()
    {
        await using var game = GameStack.Start(characters: new FakeCharacterStore(CharacterRows.Create(CharacterObjectId, "Refused")));
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");
        await SelectAsync(client, slot: 0);
        await client.SendAsync(WorldPackets.EnterWorld());
        WorldPackets.ReadUserInfo(await client.ReceiveAsync());
        WorldPackets.ReadItemList(await client.ReceiveAsync(), out _);
        WorldPackets.ReadHennaInfo(await client.ReceiveAsync());
        WorldPackets.ReadSkillList(await client.ReceiveAsync());

        await client.SendAsync(TargetPackets.Click(UnknownObjectId, actionId: 0));

        (await client.ReceiveAsync())[0].Should().Be(TargetPackets.ActionFailedOpcode);
        game.World.FindPlayer(CharacterObjectId)!.Target.Should().BeNull();
    }

    /// <summary>An attackable monster with no AI: a monster is attackable, and only an attackable creature has a colour in its selection.</summary>
    private sealed class TargetMonster(WorldRegistry registry, int objectId, NpcTemplate template) : Attackable(registry, objectId, template.Name, template);

    /// <summary>
    /// A monster template with the stats the monster needs, written here because the fixture's datapack has no NPC files: the port reads the stats block
    /// and the collision of the template, and the name is the one the client shows.
    /// </summary>
    private static NpcTemplate MonsterTemplate()
    {
        var source = XElement.Parse("""
            <npc id="20583" level="40" type="Monster" name="Timak Orc">
              <stats>
                <vitals hp="1000" hpRegen="4.5" mp="500" mpRegen="1.8" />
                <attack physical="150" magical="120" random="30" critical="4" accuracy="4" attackSpeed="253" type="SWORD" range="40" />
                <defence physical="150" magical="100" />
                <attribute><defence fire="0" water="0" wind="0" earth="0" holy="0" dark="0" /></attribute>
                <speed>
                  <walk ground="80" />
                  <run ground="174" />
                </speed>
              </stats>
            </npc>
            """);
        return new NpcTemplate(MonsterTemplateId, "Timak Orc", "Monster", 40, source);
    }
}
