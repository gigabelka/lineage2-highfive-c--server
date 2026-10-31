using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Movement;

/// <summary>
/// Movement is checked tick by tick: <see cref="WorldFixture.Step"/> runs one game tick. The distances are chosen so that no arrival
/// falls on a rounding boundary, which makes the tick of arrival exact.
/// </summary>
public sealed class CreatureMovementTests
{
    private const int StartX = 82512;
    private const int StartY = 148649;
    private const int StartZ = -3495;

    [Fact]
    public void A_creature_covers_its_speed_in_units_per_second_at_one_step_per_tick()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture, speed: 100);
        npc.SpawnMe(StartX, StartY, StartZ);
        npc.MoveToLocation(StartX + 1005, StartY, StartZ).Should().BeTrue();

        for (var step = 0; step < 10; step++)
        {
            fixture.Step();
        }

        npc.X.Should().BeInRange(StartX + 99, StartX + 101, "100 units per second is 10 units in each of 10 ticks");
    }

    [Fact]
    public void A_creature_arrives_on_the_tick_its_distance_is_covered()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture, speed: 100);
        npc.SpawnMe(StartX, StartY, StartZ);
        var arrivals = 0;
        npc.Arrived += _ => arrivals++;
        npc.MoveToLocation(StartX + 1005, StartY, StartZ);

        for (var step = 0; step < 100; step++)
        {
            fixture.Step();
        }

        npc.IsMoving.Should().BeTrue("after 100 ticks there are 5 units left");
        arrivals.Should().Be(0);

        fixture.Step();

        npc.IsMoving.Should().BeFalse();
        npc.X.Should().Be(StartX + 1005);
        arrivals.Should().Be(1);
    }

    [Fact]
    public void The_arrival_is_reported_once()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture, speed: 100);
        npc.SpawnMe(StartX, StartY, StartZ);
        var arrivals = 0;
        npc.Arrived += _ => arrivals++;
        npc.MoveToLocation(StartX + 50, StartY, StartZ);

        for (var step = 0; step < 50; step++)
        {
            fixture.Step();
        }

        arrivals.Should().Be(1);
        npc.Registry.Movement.MovingCount.Should().Be(0);
    }

    [Fact]
    public void A_move_to_the_east_faces_heading_zero_and_a_move_to_the_north_faces_a_quarter_turn()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture, speed: 100);
        npc.SpawnMe(StartX, StartY, StartZ);

        npc.MoveToLocation(StartX + 1000, StartY, StartZ);
        npc.Heading.Should().Be(0);

        npc.MoveToLocation(StartX, StartY + 1000, StartZ);
        npc.Heading.Should().BeInRange(16383, 16384, "a quarter turn is 16384 units of the client's heading");
    }

    [Fact]
    public void An_offset_stops_the_creature_short_of_the_target_by_five_units_more_than_asked()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture, speed: 100);
        npc.SpawnMe(StartX, StartY, StartZ);
        npc.MoveToLocation(StartX + 1000, StartY, StartZ, offset: 300);

        for (var step = 0; step < 200 && npc.IsMoving; step++)
        {
            fixture.Step();
        }

        npc.X.Should().BeInRange(StartX + 704, StartX + 706, "the reference stops 295 units short of a 1000-unit walk");
    }

    [Fact]
    public void A_creature_already_in_range_of_the_offset_does_not_move()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture, speed: 100);
        npc.SpawnMe(StartX, StartY, StartZ);

        npc.MoveToLocation(StartX + 100, StartY, StartZ, offset: 300).Should().BeFalse();

        npc.IsMoving.Should().BeFalse();
        npc.X.Should().Be(StartX);
    }

    [Fact]
    public void A_walk_that_ends_outside_the_map_is_refused()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture, speed: 100);
        npc.SpawnMe(StartX, StartY, StartZ);

        npc.MoveToLocation(WorldGeometry.WorldXMax + 10, StartY, StartZ).Should().BeFalse();

        npc.IsMoving.Should().BeFalse();
        npc.X.Should().Be(StartX);
    }

    [Fact]
    public void A_monster_whose_template_gives_no_walk_speed_walks_at_the_reference_minimum_of_one_tenth()
    {
        // The reference reads a walk speed of zero or less in a monster's template as 0.1, so the monster still moves.
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture, speed: 0);
        npc.SpawnMe(StartX, StartY, StartZ);

        npc.MoveSpeed.Should().Be(0.1);
        npc.MoveToLocation(StartX + 1000, StartY, StartZ).Should().BeTrue();
    }

    [Fact]
    public void A_character_without_speed_does_not_move()
    {
        var fixture = WorldFixture.Create();
        var template = PlayerFixtures.FighterTemplate with { Walk = 0 };
        var player = new Player(fixture.Registry, CharacterRecords.Create(WorldFixture.NextObjectId(), "Still", account: "account"), template, PlayerFixtures.LevelUps, new PlayerInventory([]));
        player.SpawnMe(StartX, StartY, StartZ);

        player.MoveToLocation(StartX + 1000, StartY, StartZ).Should().BeFalse();
        player.IsMoving.Should().BeFalse();
    }

    [Fact]
    public void A_stopped_creature_keeps_the_ground_it_covered_and_does_not_move_again()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture, speed: 100);
        npc.SpawnMe(StartX, StartY, StartZ);
        var arrivals = 0;
        npc.Arrived += _ => arrivals++;
        npc.MoveToLocation(StartX + 1005, StartY, StartZ);

        for (var step = 0; step < 20; step++)
        {
            fixture.Step();
        }
        npc.StopMove();
        var stoppedAt = npc.X;

        for (var step = 0; step < 10; step++)
        {
            fixture.Step();
        }

        npc.IsMoving.Should().BeFalse();
        npc.X.Should().Be(stoppedAt);
        stoppedAt.Should().BeInRange(StartX + 199, StartX + 201);
        arrivals.Should().Be(0, "a stopped move is not an arrival");
    }

    [Fact]
    public void A_stop_with_a_location_places_the_creature_there_with_its_heading()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture, speed: 100);
        npc.SpawnMe(StartX, StartY, StartZ);
        npc.MoveToLocation(StartX + 1005, StartY, StartZ);

        npc.StopMove(new Location(StartX + 300, StartY + 40, StartZ + 10, Heading: 1234));

        npc.IsMoving.Should().BeFalse();
        (npc.X, npc.Y, npc.Z, npc.Heading).Should().Be((StartX + 300, StartY + 40, StartZ + 10, 1234));
        npc.Region.Should().BeSameAs(fixture.Registry.Grid.Find(npc.X, npc.Y, npc.Z));
    }

    [Fact]
    public void A_creature_that_crosses_a_region_boundary_is_in_its_new_region_at_every_tick()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture, speed: 1000);
        npc.SpawnMe(StartX, StartY, StartZ);
        var destination = StartX + 3000;
        npc.MoveToLocation(destination, StartY, StartZ);

        for (var step = 0; step < 100 && npc.IsMoving; step++)
        {
            fixture.Step();
            npc.Region.Should().BeSameAs(fixture.Registry.Grid.Find(npc.X, npc.Y, npc.Z));
        }

        npc.IsMoving.Should().BeFalse("3000 units at 100 per tick take 30 ticks");

        npc.X.Should().Be(destination);
        npc.Region.Should().BeSameAs(fixture.Registry.Grid.Find(destination, StartY, StartZ));
        npc.Region!.IndexX.Should().NotBe(fixture.Registry.Grid.Find(StartX, StartY, StartZ)!.IndexX);
    }

    [Fact]
    public void A_creature_that_is_decayed_during_a_move_stops_moving_at_the_next_tick()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture, speed: 100);
        npc.SpawnMe(StartX, StartY, StartZ);
        npc.MoveToLocation(StartX + 1005, StartY, StartZ);

        npc.DecayMe();
        fixture.Step();

        npc.IsMoving.Should().BeFalse();
        npc.Registry.Movement.MovingCount.Should().Be(0);
    }

    [Fact]
    public void A_creature_that_must_stay_on_the_ground_stops_when_its_height_jumps()
    {
        var fixture = WorldFixture.Create();
        var mob = new TestAttackable(fixture.Registry, WorldFixture.NextObjectId(), walk: 150);
        mob.SpawnMe(StartX, StartY, StartZ);
        var arrivals = 0;
        mob.Arrived += _ => arrivals++;

        // A short walk up a 1200-unit step: the first tick would rise by 360 units.
        mob.MoveToLocation(StartX + 50, StartY, StartZ + 1200);
        fixture.Step();

        mob.IsMoving.Should().BeFalse();
        mob.Z.Should().Be(StartZ, "the height did not change");
        arrivals.Should().Be(1, "the reference reports the end of the move to the AI");
    }

    [Fact]
    public void Moving_creatures_are_counted_while_they_move()
    {
        var fixture = WorldFixture.Create();
        var npc = NewNpc(fixture, speed: 100);
        npc.SpawnMe(StartX, StartY, StartZ);

        npc.MoveToLocation(StartX + 50, StartY, StartZ);
        npc.Registry.Movement.MovingCount.Should().Be(1);

        for (var step = 0; step < 50; step++)
        {
            fixture.Step();
        }
        npc.Registry.Movement.MovingCount.Should().Be(0);
    }

    private static Npc NewNpc(WorldFixture fixture, double speed) =>
        new(fixture.Registry, WorldFixture.NextObjectId(), "Walker", NpcFixtures.Template(20583, walk: speed));

    private sealed class TestAttackable(WorldRegistry registry, int objectId, double walk) : Attackable(registry, objectId, "Mob", NpcFixtures.Template(20583, walk: walk));
}
