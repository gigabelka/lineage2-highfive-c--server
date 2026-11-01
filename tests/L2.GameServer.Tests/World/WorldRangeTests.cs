using FluentAssertions;
using L2.GameServer.Instances;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.World;

public sealed class WorldRangeTests
{
    [Fact]
    public void An_object_is_in_range_within_the_range_plus_both_collision_radii_and_not_beyond()
    {
        var fixture = WorldFixture.Create();
        var origin = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Origin");
        var near = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Near");
        var beyond = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Beyond");
        origin.SpawnMe(0, 0, 0);
        near.SpawnMe(1514, 0, 0);
        beyond.SpawnMe(1516, 0, 0);

        // The male fighter's collision radius is 7.5, so the two radii add 15 to the range of 1,500.
        WorldRange.IsInRange(1500, origin, near).Should().BeTrue();
        WorldRange.IsInRange(1500, origin, beyond).Should().BeFalse();
    }

    [Fact]
    public void An_object_in_another_instance_is_never_in_range()
    {
        var fixture = WorldFixture.Create();
        fixture.Registry.AddInstance(new InstanceWorld(5, pvp: false, exitLocation: null));
        var origin = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Origin");
        var other = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Other");
        origin.SpawnMe(0, 0, 0);
        other.SpawnMe(0, 0, 0);
        other.SetInstanceId(5).Should().BeTrue();

        WorldRange.IsInRange(1500, origin, other).Should().BeFalse();
    }
}
