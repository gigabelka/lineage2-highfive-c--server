using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.AI;
using L2.GameServer.Clients;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Actors;

/// <summary>
/// The selection of a target by a character, the HP of the target it is sent, and the first and second click on a creature, as the reference's
/// <c>setTarget</c> and <c>NpcClick</c> do them.
/// </summary>
public sealed class PlayerTargetTests
{
    private const int GiranX = 82512;
    private const int GiranY = 148649;
    private const int GiranZ = -3495;
    private const int MonsterTemplateId = 20583;
    private const int HeightBeyondReach = 5000;

    [Fact]
    public void Selecting_a_monster_shows_the_selection_the_colour_the_position_and_its_hp_and_lists_the_character_as_a_status_listener()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Selector");
        var notifier = Watch(player);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);

        player.SelectTarget(monster);

        player.Target.Should().BeSameAs(monster);
        notifier.MyTargetsSelected.Should().ContainSingle().Which.Should().Be((monster.ObjectId, player.Level - monster.Level));
        notifier.LocationsValidated.Should().ContainSingle().Which.Should().BeSameAs(monster);
        notifier.StatusesSent.Should().ContainSingle().Which.Should().BeSameAs(monster);
    }

    [Fact]
    public void The_characters_that_see_the_selector_are_shown_the_selection_and_the_selector_is_not()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Selector");
        var notifier = Watch(player);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var watcher = NewPlayer(fixture, "Watcher");
        var watcherNotifier = Watch(watcher);
        watcher.SpawnMe(GiranX + 100, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);

        player.SelectTarget(monster);

        watcherNotifier.TargetsSeenSelected.Should().ContainSingle().Which.Should().Be((player, (WorldObject)monster));
        notifier.TargetsSeenSelected.Should().BeEmpty();
    }

    [Fact]
    public void A_change_of_HP_is_sent_only_to_the_characters_that_target_the_creature()
    {
        var fixture = WorldFixture.Create();
        var targeting = NewPlayer(fixture, "Targeting");
        var targetingNotifier = Watch(targeting);
        targeting.SpawnMe(GiranX, GiranY, GiranZ);
        var bystander = NewPlayer(fixture, "Bystander");
        var bystanderNotifier = Watch(bystander);
        bystander.SpawnMe(GiranX + 100, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);
        targeting.SelectTarget(monster);

        monster.ReduceCurrentHp(10, attacker: null, skill: null);

        targetingNotifier.StatusesSent.Should().HaveCount(2, "one for the selection and one for the change");
        bystanderNotifier.StatusesSent.Should().BeEmpty();
    }

    [Fact]
    public void Switching_the_target_takes_the_character_off_the_old_creature()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Selector");
        var notifier = Watch(player);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var first = NewMonster(fixture);
        first.SpawnMe(GiranX + 300, GiranY, GiranZ);
        var second = NewMonster(fixture);
        second.SpawnMe(GiranX + 320, GiranY, GiranZ);
        player.SelectTarget(first);

        player.SelectTarget(second);
        var sentBeforeTheHit = notifier.StatusesSent.Count;
        first.ReduceCurrentHp(10, attacker: null, skill: null);

        notifier.StatusesSent.Should().HaveCount(sentBeforeTheHit, "the character no longer targets the first creature");
        notifier.TargetsSeenUnselected.Should().BeEmpty("a change of target is not a removal of one");

        second.ReduceCurrentHp(10, attacker: null, skill: null);
        notifier.StatusesSent.Should().HaveCount(sentBeforeTheHit + 1).And.Contain(second);
    }

    [Fact]
    public void Clearing_the_target_tells_the_character_and_the_characters_that_see_it()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Selector");
        var notifier = Watch(player);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var watcher = NewPlayer(fixture, "Watcher");
        var watcherNotifier = Watch(watcher);
        watcher.SpawnMe(GiranX + 100, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);
        player.SelectTarget(monster);

        player.SelectTarget(null);

        player.Target.Should().BeNull();
        notifier.TargetsSeenUnselected.Should().ContainSingle().Which.Should().BeSameAs(player);
        watcherNotifier.TargetsSeenUnselected.Should().ContainSingle().Which.Should().BeSameAs(player);
    }

    [Fact]
    public void A_target_too_far_away_in_height_is_refused_and_leaves_the_character_with_none()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Selector");
        var notifier = Watch(player);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ + HeightBeyondReach);

        player.SelectTarget(monster);

        player.Target.Should().BeNull();
        notifier.MyTargetsSelected.Should().BeEmpty();
    }

    [Fact]
    public void A_first_click_selects_and_does_not_attack()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Clicker");
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);

        player.Click(monster, shift: false);

        player.Target.Should().BeSameAs(monster);
        player.Ai.Intention.Should().Be(Intention.Idle);
    }

    [Fact]
    public void A_second_click_on_a_selected_monster_starts_the_attack()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Clicker");
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);
        player.Click(monster, shift: false);

        player.Click(monster, shift: false);

        player.Ai.Intention.Should().Be(Intention.Attack);
    }

    [Fact]
    public void A_shift_click_only_selects_even_on_a_selected_monster()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Clicker");
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);
        player.Click(monster, shift: false);

        player.Click(monster, shift: true);

        player.Ai.Intention.Should().Be(Intention.Idle);
    }

    [Fact]
    public void A_second_click_on_a_dead_monster_does_not_attack_it()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Clicker");
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);
        player.Click(monster, shift: false);
        monster.Die();

        player.Click(monster, shift: false);

        player.Ai.Intention.Should().Be(Intention.Idle);
    }

    [Fact]
    public void Forgetting_the_target_clears_it_without_a_packet_and_stops_the_status_of_the_creature()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Leaving");
        var notifier = Watch(player);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);
        player.SelectTarget(monster);
        var sentBefore = notifier.StatusesSent.Count;
        var unselectedBefore = notifier.TargetsSeenUnselected.Count;

        player.ForgetTarget();
        monster.ReduceCurrentHp(10, attacker: null, skill: null);

        player.Target.Should().BeNull();
        notifier.StatusesSent.Should().HaveCount(sentBefore);
        notifier.TargetsSeenUnselected.Should().HaveCount(unselectedBefore);
    }

    private static Player NewPlayer(WorldFixture fixture, string name) => PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), name, level: 10);

    /// <summary>An attackable monster: the monsters of the reference are attackable, and only an attackable creature is attacked by a click.</summary>
    private static TestMonster NewMonster(WorldFixture fixture) => new(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(MonsterTemplateId));

    /// <summary>Gives the character a client that records what it is shown.</summary>
    private static RecordingNotifier Watch(Player player)
    {
        var notifier = new RecordingNotifier();
        player.Notifier = notifier;
        return notifier;
    }
}
