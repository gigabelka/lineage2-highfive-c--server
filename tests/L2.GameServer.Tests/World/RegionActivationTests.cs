using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.World;

public sealed class RegionActivationTests
{
    private const int GiranX = 82512;
    private const int GiranY = 148649;
    private const int GiranZ = -3495;
    private static readonly bool[] TurnedOn = [true];

    [Fact]
    public void A_playable_object_activates_its_own_region_at_once()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture);

        player.SpawnMe(GiranX, GiranY, GiranZ);

        player.Region!.IsActive.Should().BeTrue();
    }

    [Fact]
    public void The_neighbours_turn_on_only_after_the_turn_on_delay()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var neighbour = player.Region!.Surrounding[1];
        neighbour.IsActive.Should().BeFalse();

        fixture.Scheduler.Advance(TimeSpan.FromMilliseconds(999));
        neighbour.IsActive.Should().BeFalse("a character passing through must not wake the neighbourhood");

        fixture.Scheduler.Advance(TimeSpan.FromMilliseconds(1));
        neighbour.IsActive.Should().BeTrue();
    }

    [Fact]
    public void A_region_that_holds_only_non_playable_objects_stays_inactive()
    {
        var fixture = WorldFixture.Create();
        var npc = new Npc(fixture.Registry, WorldFixture.NextObjectId(), "Monster", templateId: 20583);

        npc.SpawnMe(GiranX, GiranY, GiranZ);

        npc.Region!.IsActive.Should().BeFalse();
    }

    [Fact]
    public void A_region_far_from_every_player_stays_inactive()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        var distant = fixture.Registry.Grid.Find(GiranX + 30000, GiranY, GiranZ)!;

        fixture.Scheduler.Advance(TimeSpan.FromSeconds(5));

        distant.IsActive.Should().BeFalse();
    }

    [Fact]
    public void The_neighbourhood_turns_off_after_the_turn_off_delay_once_no_player_is_near()
    {
        var fixture = WorldFixture.Create();
        var player = NewPlayer(fixture);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        fixture.Scheduler.Advance(TimeSpan.FromSeconds(1));
        var region = player.Region!;
        var neighbour = region.Surrounding[1];

        player.DecayMe();
        fixture.Scheduler.Advance(TimeSpan.FromSeconds(89));
        neighbour.IsActive.Should().BeTrue("the turn-off waits 90 seconds");

        fixture.Scheduler.Advance(TimeSpan.FromSeconds(1));
        neighbour.IsActive.Should().BeFalse();
        region.IsActive.Should().BeFalse();
    }

    [Fact]
    public void The_neighbourhood_stays_on_while_another_player_is_near()
    {
        var fixture = WorldFixture.Create();
        var leaving = NewPlayer(fixture);
        leaving.SpawnMe(GiranX, GiranY, GiranZ);
        var leavingRegion = leaving.Region!;
        var staying = NewPlayer(fixture);
        staying.SpawnMe(GiranX + 3000, GiranY, GiranZ); // the neighbouring region
        var stayingRegion = staying.Region!;

        leaving.DecayMe();
        fixture.Scheduler.Advance(TimeSpan.FromSeconds(91));

        leavingRegion.IsActive.Should().BeTrue("the staying player is in its neighbourhood");
        stayingRegion.IsActive.Should().BeTrue();
    }

    [Fact]
    public void Turning_a_region_off_switches_off_the_ai_of_the_objects_inside_it()
    {
        var fixture = WorldFixture.Create();
        var probe = new ProbeNpc(fixture.Registry, WorldFixture.NextObjectId());
        probe.SpawnMe(GiranX + 100, GiranY, GiranZ);
        var player = NewPlayer(fixture);
        player.SpawnMe(GiranX, GiranY, GiranZ);
        probe.Activity.Should().Equal(TurnedOn, "the player turned the region on");

        player.DecayMe();
        fixture.Scheduler.Advance(TimeSpan.FromSeconds(90));

        probe.Activity.Should().Equal(TurnedOn.Concat([false]), "the empty region is turned off after the delay");
    }

    [Fact]
    public void With_grids_always_on_every_region_is_active_and_nothing_is_scheduled()
    {
        var fixture = WorldFixture.Create(WorldFixture.DefaultConfig with { GridsAlwaysOn = true });
        var npc = new Npc(fixture.Registry, WorldFixture.NextObjectId(), "Monster", templateId: 20583);

        npc.SpawnMe(GiranX, GiranY, GiranZ);

        npc.Region!.IsActive.Should().BeTrue();
        npc.Region!.Surrounding.Should().OnlyContain(region => region.IsActive);
        fixture.Scheduler.PendingCount.Should().Be(0);
    }

    private static Player NewPlayer(WorldFixture fixture) =>
        new(fixture.Registry, WorldFixture.NextObjectId(), "Hero", characterId: 1, accountName: "account");

    /// <summary>An NPC that records every change of its region's activity, to see the AI switch without AI.</summary>
    private sealed class ProbeNpc(WorldRegistry registry, int objectId) : Npc(registry, objectId, "Probe", templateId: 1)
    {
        public List<bool> Activity { get; } = [];

        protected internal override void OnRegionActivityChanged(bool active) => Activity.Add(active);
    }
}
