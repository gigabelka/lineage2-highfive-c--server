using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Instances;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.World;

public sealed class WorldRegistryTests
{
    // The Giran sandbox point, which is also the place the spawns and the visibility tests stand on.
    private const int GiranX = 82512;
    private const int GiranY = 148649;
    private const int GiranZ = -3495;

    [Fact]
    public void A_spawned_object_is_found_by_its_id_and_stands_in_its_region()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture);

        npc.SpawnMe(GiranX, GiranY, GiranZ);

        fixture.Registry.FindObject(npc.ObjectId).Should().BeSameAs(npc);
        npc.IsSpawned.Should().BeTrue();
        npc.Region.Should().BeSameAs(fixture.Registry.Grid.Find(GiranX, GiranY, GiranZ));
        npc.InstanceId.Should().Be(WorldRegistry.UniverseInstanceId);
    }

    [Fact]
    public void A_decayed_object_is_removed_from_the_registry_and_from_every_view()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Watcher");
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var npc = NewNpc(fixture);
        npc.SpawnMe(GiranX + 500, GiranY, GiranZ);
        WorldRegistry.GetVisibleObjects<Npc>(player).Should().ContainSingle().Which.Should().BeSameAs(npc);

        npc.DecayMe();

        fixture.Registry.FindObject(npc.ObjectId).Should().BeNull();
        npc.IsSpawned.Should().BeFalse();
        npc.Region.Should().BeNull();
        WorldRegistry.GetVisibleObjects<Npc>(player).Should().BeEmpty();
    }

    [Fact]
    public void Objects_in_the_neighbouring_regions_are_visible_and_those_further_away_are_not()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Watcher");
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var near = NewNpc(fixture);
        near.SpawnMe(GiranX + 2000, GiranY, GiranZ);
        var far = NewNpc(fixture);
        far.SpawnMe(GiranX + 20000, GiranY, GiranZ);

        var visible = WorldRegistry.GetVisibleObjects<Npc>(player);

        visible.Should().Contain(near);
        visible.Should().NotContain(far);
    }

    [Fact]
    public void An_object_in_another_instance_is_not_visible_even_at_the_same_coordinates()
    {
        var fixture = WorldFixture.Create();
        fixture.Registry.AddInstance(new InstanceWorld(5, pvp: false, exitLocation: null));
        var player = NewPlayer(fixture, "Shared world");
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var npc = NewNpc(fixture);
        npc.SpawnMe(GiranX, GiranY, GiranZ, instanceId: 5);

        WorldRegistry.GetVisibleObjects<Npc>(player).Should().BeEmpty();
        WorldRegistry.GetVisibleObjects<WorldObject>(npc).Should().BeEmpty();
    }

    [Fact]
    public void Objects_in_the_same_instance_see_each_other()
    {
        var fixture = WorldFixture.Create();
        fixture.Registry.AddInstance(new InstanceWorld(5, pvp: false, exitLocation: null));
        var first = NewPlayer(fixture, "First");
        first.SpawnMe(GiranX, GiranY, GiranZ, instanceId: 5);
        var second = NewPlayer(fixture, "Second");
        second.SpawnMe(GiranX + 100, GiranY, GiranZ, instanceId: 5);

        WorldRegistry.GetVisibleObjects<Player>(first).Should().ContainSingle().Which.Should().BeSameAs(second);
    }

    [Fact]
    public void Moving_across_a_region_boundary_moves_the_object_to_its_new_region_and_changes_the_view()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Walker");
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var npc = NewNpc(fixture);
        npc.SpawnMe(GiranX + 3000, GiranY, GiranZ);
        WorldRegistry.GetVisibleObjects<Npc>(player).Should().Contain(npc);

        player.SetXyz(GiranX + 10000, GiranY, GiranZ);

        player.Region.Should().BeSameAs(fixture.Registry.Grid.Find(GiranX + 10000, GiranY, GiranZ));
        WorldRegistry.GetVisibleObjects<Npc>(player).Should().NotContain(npc);
    }

    [Fact]
    public void Moving_a_spawned_object_outside_the_map_is_refused_and_its_position_is_kept()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Walker");
        player.SpawnMe(GiranX, GiranY, GiranZ);

        Action move = () => player.SetXyz(WorldGeometry.WorldXMax, GiranY, GiranZ);

        move.Should().Throw<ArgumentOutOfRangeException>();
        player.X.Should().Be(GiranX);
        player.Region.Should().BeSameAs(fixture.Registry.Grid.Find(GiranX, GiranY, GiranZ));
    }

    [Fact]
    public void A_spawn_point_beyond_the_edge_is_clamped_into_the_map()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture);

        npc.SpawnMe(WorldGeometry.WorldXMax + 1000, GiranY, GiranZ);

        npc.X.Should().Be(WorldGeometry.WorldXMax - 5000);
        npc.IsSpawned.Should().BeTrue();
    }

    [Fact]
    public void An_object_cannot_be_spawned_twice()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture);
        npc.SpawnMe(GiranX, GiranY, GiranZ);

        Action again = () => npc.SpawnMe(GiranX, GiranY, GiranZ);

        again.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void A_duplicate_object_id_is_refused_and_the_second_object_is_left_out_of_the_world()
    {
        var fixture = WorldFixture.Create();
        var id = WorldFixture.NextObjectId();
        var first = new Npc(fixture.Registry, id, "First", NpcFixtures.Template(1));
        var second = new Npc(fixture.Registry, id, "Second", NpcFixtures.Template(2));
        first.SpawnMe(GiranX, GiranY, GiranZ);

        Action spawn = () => second.SpawnMe(GiranX, GiranY, GiranZ);

        spawn.Should().Throw<InvalidOperationException>();
        second.IsSpawned.Should().BeFalse();
        second.Region.Should().BeNull();
        fixture.Registry.FindObject(id).Should().BeSameAs(first);
    }

    [Fact]
    public void Spawning_into_an_instance_that_does_not_exist_is_refused()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture);

        Action spawn = () => npc.SpawnMe(GiranX, GiranY, GiranZ, instanceId: 77);

        spawn.Should().Throw<ArgumentOutOfRangeException>();
        npc.IsSpawned.Should().BeFalse();
    }

    [Fact]
    public void Changing_to_an_instance_that_does_not_exist_changes_nothing()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture);
        npc.SpawnMe(GiranX, GiranY, GiranZ);

        npc.SetInstanceId(77).Should().BeFalse();

        npc.InstanceId.Should().Be(WorldRegistry.UniverseInstanceId);
    }

    [Fact]
    public void A_negative_instance_id_is_never_assigned()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture);
        npc.SpawnMe(GiranX, GiranY, GiranZ);

        npc.SetInstanceId(WorldRegistry.MultiverseInstanceId).Should().BeFalse();

        npc.InstanceId.Should().Be(WorldRegistry.UniverseInstanceId);
    }

    [Fact]
    public void Ranged_queries_use_the_3D_distance()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture, "Watcher");
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var npc = NewNpc(fixture);
        npc.SpawnMe(GiranX + 500, GiranY, GiranZ + 1000); // 1118 units away in 3D, 500 in 2D

        WorldRegistry.GetVisibleObjectsInRange<Npc>(player, 1000).Should().BeEmpty();
        WorldRegistry.GetVisibleObjectsInRange<Npc>(player, 1200).Should().ContainSingle().Which.Should().BeSameAs(npc);
    }

    private static Player NewPlayer(WorldFixture fixture, string name) => PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), name);

    private static Npc NewNpc(WorldFixture fixture) => new(fixture.Registry, WorldFixture.NextObjectId(), "Monster", NpcFixtures.Template(20583));
}
