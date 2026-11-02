using FluentAssertions;
using L2.GameServer.Characters;
using L2.Integration.Tests.GameServer.Support;
using L2.Integration.Tests.LoginServer.Support;
using static L2.Integration.Tests.GameServer.Support.GameSession;
using Xunit;

namespace L2.Integration.Tests.GameServer;

/// <summary>
/// The client's skill list over loopback sockets: a character that enters the world is sent the skills its class tree gives it and the ones the store
/// held for it, and the learned ones are written back when it leaves.
/// </summary>
public sealed class SkillClientTests
{
    private const int AutomaticSkill = 9000;
    private const int TrainerSkill = 9001;

    [Fact]
    public async Task Entering_sends_the_automatic_and_the_stored_skills_and_the_save_keeps_them()
    {
        var store = new FakeCharacterStore(CharacterRows.Create(1, "Skilled")).WithSkills(1, new StoredSkill(TrainerSkill, 1));
        await using var game = GameStack.Start(characters: store);
        await using var client = await GameClientSimulator.ConnectAsync(game.ClientEndPoint);
        await LogInAsync(game, client, "alice");

        await SelectAsync(client, slot: 0);
        await client.SendAsync(WorldPackets.EnterWorld());
        WorldPackets.ReadUserInfo(await client.ReceiveAsync());
        WorldPackets.ReadItemList(await client.ReceiveAsync(), out _);
        WorldPackets.ReadHennaInfo(await client.ReceiveAsync());

        var skills = WorldPackets.ReadSkillList(await client.ReceiveAsync());

        skills.Select(skill => (skill.Id, skill.Level, skill.Passive, skill.Disabled, skill.Enchantable)).Should().Equal(
            (AutomaticSkill, 1, true, false, false),
            (TrainerSkill, 1, false, false, false));

        await client.DisposeAsync();

        await Wait.UntilAsync(() => store.Saved.Count == 1, "the character to leave the world and be saved");
        // The automatic skill is taught at load, and both are the character's learned skills.
        store.SkillsOf(1).Should().Equal(new StoredSkill(AutomaticSkill, 1), new StoredSkill(TrainerSkill, 1));
    }
}
