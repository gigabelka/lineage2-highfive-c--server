using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Instances;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace L2.GameServer.Tests.Instances;

public sealed class InstanceManagerTests
{
    // The Giran sandbox point, used as the exit of most instances in these tests.
    private const int GiranX = 82512;
    private const int GiranY = 148649;
    private const int GiranZ = -3495;

    // The Timak Outpost default of the trainer, a second place inside the map.
    private const int TimakX = 72300;
    private const int TimakY = 81100;
    private const int TimakZ = -3474;

    [Fact]
    public void The_reserved_instances_exist_and_are_never_destroyed()
    {
        var fixture = WorldFixture.Create();
        var manager = NewManager(fixture);

        manager.Find(WorldRegistry.UniverseInstanceId).Should().NotBeNull();
        manager.Find(WorldRegistry.MultiverseInstanceId).Should().NotBeNull();
        manager.DestroyInstance(WorldRegistry.UniverseInstanceId).Should().BeFalse();
        manager.DestroyInstance(WorldRegistry.MultiverseInstanceId).Should().BeFalse();
        manager.Find(WorldRegistry.UniverseInstanceId).Should().NotBeNull();
    }

    [Fact]
    public void The_first_dynamic_instance_takes_id_300000_and_the_next_ones_follow()
    {
        var fixture = WorldFixture.Create();
        var manager = NewManager(fixture);

        var first = manager.CreateInstance(pvp: false, GiranExit());
        var second = manager.CreateInstance(pvp: false, GiranExit());

        first.Should().Be(300000);
        second.Should().Be(300001);
    }

    [Fact]
    public void The_allocator_skips_an_id_that_is_already_taken()
    {
        var fixture = WorldFixture.Create();
        fixture.Registry.AddInstance(new InstanceWorld(300000, pvp: false, exitLocation: null));
        var manager = NewManager(fixture);

        manager.CreateInstance(pvp: false, GiranExit()).Should().Be(300001);
    }

    [Fact]
    public void An_instance_keeps_its_pvp_flag_and_its_exit_location()
    {
        var fixture = WorldFixture.Create();
        var manager = NewManager(fixture);

        var id = manager.CreateInstance(pvp: true, new Location(TimakX, TimakY, TimakZ));

        var instance = manager.Find(id);
        instance!.Pvp.Should().BeTrue();
        instance.ExitLocation.Should().Be(new Location(TimakX, TimakY, TimakZ));
    }

    [Fact]
    public void An_exit_location_outside_the_map_is_refused()
    {
        var fixture = WorldFixture.Create();
        var manager = NewManager(fixture);

        Action create = () => manager.CreateInstance(pvp: false, new Location(WorldGeometry.WorldXMax, GiranY, GiranZ));

        create.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void A_player_who_enters_an_instance_is_counted_in_it_and_leaves_when_moved_back()
    {
        var fixture = WorldFixture.Create();
        var manager = NewManager(fixture);
        var id = manager.CreateInstance(pvp: false, GiranExit());
        var player = NewPlayer(fixture);
        player.SpawnMe(GiranX, GiranY, GiranZ);

        player.SetInstanceId(id).Should().BeTrue();
        manager.Find(id)!.ContainsPlayer(player.ObjectId).Should().BeTrue();

        player.SetInstanceId(WorldRegistry.UniverseInstanceId).Should().BeTrue();
        manager.Find(id)!.ContainsPlayer(player.ObjectId).Should().BeFalse();
    }

    [Fact]
    public void Destroying_an_instance_removes_its_npcs_from_the_world()
    {
        var fixture = WorldFixture.Create();
        var manager = NewManager(fixture);
        var id = manager.CreateInstance(pvp: false, GiranExit());
        var npc = NewNpc(fixture);
        npc.SpawnMe(GiranX + 100, GiranY, GiranZ, id);

        manager.DestroyInstance(id).Should().BeTrue();

        npc.IsSpawned.Should().BeFalse();
        fixture.Registry.FindObject(npc.ObjectId).Should().BeNull();
        manager.Find(id).Should().BeNull();
    }

    [Fact]
    public void Destroying_an_instance_sends_its_players_to_the_exit_in_the_shared_world()
    {
        var fixture = WorldFixture.Create();
        var manager = NewManager(fixture);
        var id = manager.CreateInstance(pvp: false, new Location(TimakX, TimakY, TimakZ));
        var player = NewPlayer(fixture);
        player.SpawnMe(GiranX, GiranY, GiranZ, id);

        manager.DestroyInstance(id).Should().BeTrue();

        player.InstanceId.Should().Be(WorldRegistry.UniverseInstanceId);
        (player.X, player.Y, player.Z).Should().Be((TimakX, TimakY, TimakZ));
        player.Region.Should().BeSameAs(fixture.Registry.Grid.Find(TimakX, TimakY, TimakZ));
    }

    [Fact]
    public void Destroying_an_instance_leaves_the_shared_world_and_other_instances_alone()
    {
        var fixture = WorldFixture.Create();
        var manager = NewManager(fixture);
        var destroyed = manager.CreateInstance(pvp: false, GiranExit());
        var kept = manager.CreateInstance(pvp: false, GiranExit());
        var outside = NewPlayer(fixture);
        outside.SpawnMe(GiranX, GiranY, GiranZ);
        var inKept = NewPlayer(fixture);
        inKept.SpawnMe(GiranX, GiranY, GiranZ, kept);

        manager.DestroyInstance(destroyed).Should().BeTrue();

        outside.InstanceId.Should().Be(WorldRegistry.UniverseInstanceId);
        outside.IsSpawned.Should().BeTrue();
        inKept.InstanceId.Should().Be(kept);
        manager.Find(kept)!.ContainsPlayer(inKept.ObjectId).Should().BeTrue();
    }

    [Fact]
    public void A_stale_occupant_of_a_destroyed_instance_is_dropped_from_its_list()
    {
        var fixture = WorldFixture.Create();
        var manager = NewManager(fixture);
        var id = manager.CreateInstance(pvp: false, GiranExit());
        var instance = manager.Find(id)!;
        var player = NewPlayer(fixture);
        player.SpawnMe(GiranX, GiranY, GiranZ, id);
        player.DecayMe();

        manager.DestroyInstance(id).Should().BeTrue();

        instance.PlayerIds.Should().BeEmpty("the offline character is dropped without being moved");
        manager.Find(id).Should().BeNull();
    }

    [Fact]
    public void Destroying_an_unknown_or_already_destroyed_instance_returns_false()
    {
        var fixture = WorldFixture.Create();
        var manager = NewManager(fixture);
        var id = manager.CreateInstance(pvp: false, GiranExit());

        manager.DestroyInstance(id).Should().BeTrue();

        manager.DestroyInstance(id).Should().BeFalse();
        manager.DestroyInstance(999999).Should().BeFalse();
    }

    [Fact]
    public void Teleporting_into_an_instance_changes_the_instance_and_the_position_in_one_step()
    {
        var fixture = WorldFixture.Create();
        var manager = NewManager(fixture);
        var id = manager.CreateInstance(pvp: false, GiranExit());
        var player = NewPlayer(fixture);
        player.SpawnMe(GiranX, GiranY, GiranZ);

        fixture.Registry.Teleport(player, TimakX, TimakY, TimakZ, id).Should().BeTrue();

        player.InstanceId.Should().Be(id);
        (player.X, player.Y, player.Z).Should().Be((TimakX, TimakY, TimakZ));
        player.Region.Should().BeSameAs(fixture.Registry.Grid.Find(TimakX, TimakY, TimakZ));
        manager.Find(id)!.ContainsPlayer(player.ObjectId).Should().BeTrue();
    }

    [Fact]
    public void Teleporting_into_an_unknown_instance_changes_nothing()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture);
        player.SpawnMe(GiranX, GiranY, GiranZ);

        fixture.Registry.Teleport(player, TimakX, TimakY, TimakZ, 999999).Should().BeFalse();

        player.InstanceId.Should().Be(WorldRegistry.UniverseInstanceId);
        player.X.Should().Be(GiranX);
    }

    [Fact]
    public void Teleporting_outside_the_map_is_refused_before_anything_changes()
    {
        var fixture = WorldFixture.Create();
        var manager = NewManager(fixture);
        var id = manager.CreateInstance(pvp: false, GiranExit());
        var player = NewPlayer(fixture);
        player.SpawnMe(GiranX, GiranY, GiranZ);

        Action teleport = () => fixture.Registry.Teleport(player, WorldGeometry.WorldXMax, GiranY, GiranZ, id);

        teleport.Should().Throw<ArgumentOutOfRangeException>();
        player.InstanceId.Should().Be(WorldRegistry.UniverseInstanceId);
        manager.Find(id)!.ContainsPlayer(player.ObjectId).Should().BeFalse();
    }

    private static Location GiranExit() => new(GiranX, GiranY, GiranZ);

    private static InstanceManager NewManager(WorldFixture fixture) =>
        new(fixture.Registry, NullLogger<InstanceManager>.Instance);

    private static Player NewPlayer(WorldFixture fixture) =>
        new(fixture.Registry, WorldFixture.NextObjectId(), "Traveller", characterId: 1, accountName: "account");

    private static Npc NewNpc(WorldFixture fixture) => new(fixture.Registry, WorldFixture.NextObjectId(), "Monster", templateId: 20583);
}
