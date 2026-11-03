using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Instances;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.World;

public sealed class WorldVisibilityTests
{
    private const int GiranX = 82512;
    private const int GiranY = 148649;
    private const int GiranZ = -3495;

    /// <summary>A distance that puts an object outside the 27 regions around Giran.</summary>
    private const int FarAway = 30000;

    [Fact]
    public void A_character_is_shown_a_monster_that_spawns_near_it()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Watcher");
        var notifier = Watch(player);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var monster = NewMonster(fixture);

        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);

        notifier.ObjectsSeen.Should().ContainSingle().Which.Should().BeSameAs(monster);
    }

    [Fact]
    public void A_character_entering_the_world_is_shown_the_objects_already_near_it_and_they_are_shown_it()
    {
        var fixture = WorldFixture.Create();
        var first = NewPlayer(fixture, "First");
        var firstNotifier = Watch(first);
        first.SpawnMe(GiranX, GiranY, GiranZ);
        var second = NewPlayer(fixture, "Second");
        var secondNotifier = Watch(second);
        second.SpawnMe(GiranX + 100, GiranY, GiranZ);
        var entering = NewPlayer(fixture, "Entering");
        var enteringNotifier = Watch(entering);

        entering.SpawnMe(GiranX + 200, GiranY, GiranZ);

        enteringNotifier.ObjectsSeen.Should().BeEquivalentTo(new WorldObject[] { first, second });
        firstNotifier.ObjectsSeen.Should().Contain(entering);
        secondNotifier.ObjectsSeen.Should().Contain(entering);
    }

    [Fact]
    public void A_character_is_not_shown_itself()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Alone");
        var notifier = Watch(player);

        player.SpawnMe(GiranX, GiranY, GiranZ);

        notifier.ObjectsSeen.Should().BeEmpty();
    }

    [Fact]
    public void Objects_in_different_instances_do_not_see_each_other_even_at_the_same_point()
    {
        var fixture = WorldFixture.Create();
        fixture.Registry.AddInstance(new InstanceWorld(5, pvp: false, exitLocation: null));
        var universe = NewPlayer(fixture, "Universe");
        var universeNotifier = Watch(universe);
        universe.SpawnMe(GiranX, GiranY, GiranZ);
        var instanced = NewPlayer(fixture, "Instanced");
        var instancedNotifier = Watch(instanced);

        instanced.SpawnMe(GiranX, GiranY, GiranZ, 5);

        universeNotifier.ObjectsSeen.Should().BeEmpty();
        instancedNotifier.ObjectsSeen.Should().BeEmpty();
    }

    [Fact]
    public void A_character_that_walks_out_of_view_makes_the_monster_it_left_forgotten_and_sees_it_again_on_return()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Walker");
        var notifier = Watch(player);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);
        notifier.ObjectsSeen.Should().ContainSingle();

        player.SetXyz(GiranX + FarAway, GiranY, GiranZ);

        notifier.ObjectsForgotten.Should().ContainSingle().Which.Should().BeSameAs(monster);

        player.SetXyz(GiranX + 300, GiranY, GiranZ);

        notifier.ObjectsSeen.Should().HaveCount(2).And.Contain(monster);
    }

    [Fact]
    public void A_monster_that_walks_out_of_view_is_forgotten_by_the_character_that_saw_it()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Watcher");
        var notifier = Watch(player);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);

        monster.SetXyz(GiranX + FarAway, GiranY, GiranZ);

        notifier.ObjectsForgotten.Should().ContainSingle().Which.Should().BeSameAs(monster);
    }

    [Fact]
    public void A_decaying_monster_is_forgotten_by_the_characters_that_saw_it()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Watcher");
        var notifier = Watch(player);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);

        monster.DecayMe();

        notifier.ObjectsForgotten.Should().ContainSingle().Which.Should().BeSameAs(monster);
    }

    [Fact]
    public void A_decaying_character_is_forgotten_by_the_others_and_is_not_told_about_them()
    {
        var fixture = WorldFixture.Create();
        var leaving = NewPlayer(fixture, "Leaving");
        var leavingNotifier = Watch(leaving);
        leaving.SpawnMe(GiranX, GiranY, GiranZ);
        var staying = NewPlayer(fixture, "Staying");
        var stayingNotifier = Watch(staying);
        staying.SpawnMe(GiranX + 100, GiranY, GiranZ);

        leaving.DecayMe();

        stayingNotifier.ObjectsForgotten.Should().ContainSingle().Which.Should().BeSameAs(leaving);
        leavingNotifier.ObjectsForgotten.Should().BeEmpty();
    }

    [Fact]
    public void A_walk_is_shown_to_the_characters_that_see_the_walker_and_to_the_walker()
    {
        var fixture = WorldFixture.Create();
        var walker = NewPlayer(fixture, "Walker");
        var walkerNotifier = Watch(walker);
        walker.SpawnMe(GiranX, GiranY, GiranZ);
        var watcher = NewPlayer(fixture, "Watcher");
        var watcherNotifier = Watch(watcher);
        watcher.SpawnMe(GiranX + 100, GiranY, GiranZ);

        walker.MoveToLocation(GiranX + 500, GiranY, GiranZ).Should().BeTrue();

        watcherNotifier.Walks.Should().ContainSingle().Which.Should().Be((walker, GiranX + 500, GiranY, GiranZ));
        walkerNotifier.Walks.Should().ContainSingle().Which.Should().Be((walker, GiranX + 500, GiranY, GiranZ));
    }

    [Fact]
    public void A_stop_of_a_character_is_shown_to_the_character_and_to_the_characters_that_see_it()
    {
        var fixture = WorldFixture.Create();
        var walker = NewPlayer(fixture, "Walker");
        var walkerNotifier = Watch(walker);
        walker.SpawnMe(GiranX, GiranY, GiranZ);
        var watcher = NewPlayer(fixture, "Watcher");
        var watcherNotifier = Watch(watcher);
        watcher.SpawnMe(GiranX + 100, GiranY, GiranZ);

        walker.StopMove();

        watcherNotifier.Stops.Should().ContainSingle().Which.Should().BeSameAs(walker);
        walkerNotifier.Stops.Should().ContainSingle().Which.Should().BeSameAs(walker);
    }

    [Fact]
    public void A_monster_walk_is_shown_only_to_the_characters_near_it()
    {
        var fixture = WorldFixture.Create();
        var near = NewPlayer(fixture, "Near");
        var nearNotifier = Watch(near);
        near.SpawnMe(GiranX, GiranY, GiranZ);
        var far = NewPlayer(fixture, "Far");
        var farNotifier = Watch(far);
        far.SpawnMe(GiranX + FarAway, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);

        monster.MoveToLocation(GiranX + 600, GiranY, GiranZ).Should().BeTrue();

        nearNotifier.Walks.Should().ContainSingle().Which.Creature.Should().BeSameAs(monster);
        farNotifier.Walks.Should().BeEmpty();
    }

    [Fact]
    public void A_stop_is_shown_to_the_characters_that_see_the_creature()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Watcher");
        var notifier = Watch(player);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var monster = NewMonster(fixture);
        monster.SpawnMe(GiranX + 300, GiranY, GiranZ);

        monster.StopMove();

        notifier.Stops.Should().ContainSingle().Which.Should().BeSameAs(monster);
    }

    [Fact]
    public void Changing_instance_forgets_the_objects_of_the_old_instance_and_shows_those_of_the_new_one()
    {
        var fixture = WorldFixture.Create();
        fixture.Registry.AddInstance(new InstanceWorld(5, pvp: false, exitLocation: null));
        var player = NewPlayer(fixture, "Mover");
        var notifier = Watch(player);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var outside = NewMonster(fixture);
        outside.SpawnMe(GiranX + 300, GiranY, GiranZ);
        var inside = NewMonster(fixture);
        inside.SpawnMe(GiranX + 300, GiranY, GiranZ, 5);

        player.SetInstanceId(5).Should().BeTrue();

        notifier.ObjectsForgotten.Should().ContainSingle().Which.Should().BeSameAs(outside);
        notifier.ObjectsSeen.Should().Contain(inside);
    }

    [Fact]
    public void A_servitor_is_shown_to_its_owner_and_to_the_characters_near_it_and_they_are_shown_it()
    {
        var fixture = WorldFixture.Create();
        var owner = NewPlayer(fixture, "Owner");
        var ownerNotifier = Watch(owner);
        owner.SpawnMe(GiranX, GiranY, GiranZ);
        var watcher = NewPlayer(fixture, "Watcher");
        var watcherNotifier = Watch(watcher);
        watcher.SpawnMe(GiranX + 100, GiranY, GiranZ);
        var servitor = NewServitor(fixture, owner);

        servitor.SpawnMe(GiranX + 50, GiranY, GiranZ);

        ownerNotifier.ObjectsSeen.Should().Contain(servitor);
        watcherNotifier.ObjectsSeen.Should().Contain(servitor);
    }

    [Fact]
    public void A_servitor_that_leaves_the_world_is_forgotten_by_its_owner_and_by_the_characters_near_it()
    {
        var fixture = WorldFixture.Create();
        var owner = NewPlayer(fixture, "Owner");
        var ownerNotifier = Watch(owner);
        owner.SpawnMe(GiranX, GiranY, GiranZ);
        var watcher = NewPlayer(fixture, "Watcher");
        var watcherNotifier = Watch(watcher);
        watcher.SpawnMe(GiranX + 100, GiranY, GiranZ);
        var servitor = NewServitor(fixture, owner);
        servitor.SpawnMe(GiranX + 50, GiranY, GiranZ);

        servitor.DecayMe();

        ownerNotifier.ObjectsForgotten.Should().ContainSingle().Which.Should().BeSameAs(servitor);
        watcherNotifier.ObjectsForgotten.Should().ContainSingle().Which.Should().BeSameAs(servitor);
    }

    private static Player NewPlayer(WorldFixture fixture, string name) => PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), name);

    private static Servitor NewServitor(WorldFixture fixture, Player owner) =>
        new(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(14114), owner, 1111, 1_200_000);

    private static Npc NewMonster(WorldFixture fixture) => new(fixture.Registry, WorldFixture.NextObjectId(), "Monster", NpcFixtures.Template(20583));

    /// <summary>Gives the character a client that records what it is shown.</summary>
    private static RecordingNotifier Watch(Player player)
    {
        var notifier = new RecordingNotifier();
        player.Notifier = notifier;
        return notifier;
    }
}
