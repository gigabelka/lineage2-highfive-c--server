using FluentAssertions;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Stats;

public sealed class GeometryTests
{
    [Fact]
    public void The_heading_of_a_direction_is_in_the_clients_units_and_truncated_as_the_reference_truncates_it()
    {
        Geometry.HeadingFrom(0, 0, 100, 0).Should().Be(0, "east is heading zero");
        Geometry.HeadingFrom(0, 0, 0, 100).Should().Be(16383, "90 degrees times 182.044444444 is just under 16384, and the reference truncates it");
    }

    [Fact]
    public void The_angle_of_a_direction_is_in_degrees_from_zero_to_three_hundred_and_sixty()
    {
        Geometry.AngleFrom(0, 0, -100, 0).Should().BeApproximately(180, 1e-9);
        Geometry.AngleFrom(0, 0, 0, -100).Should().BeApproximately(270, 1e-9, "a negative angle gets a full turn added");
    }

    [Fact]
    public void A_target_that_faces_away_from_the_attacker_is_attacked_from_behind()
    {
        var registry = WorldFixture.Create().Registry;
        var attacker = PlayerFixtures.Create(registry, 1, "Attacker");
        var target = new TestMonster(registry, 2, NpcFixtures.Template(20583));
        attacker.SpawnMe(0, 0, 0);
        target.SpawnMe(100, 0, 0);
        target.SetHeading(0);

        attacker.IsBehind(target).Should().BeTrue();
        attacker.IsInFrontOf(target).Should().BeFalse();
    }

    [Fact]
    public void A_target_that_faces_the_attacker_is_attacked_from_the_front()
    {
        var registry = WorldFixture.Create().Registry;
        var attacker = PlayerFixtures.Create(registry, 3, "Attacker");
        var target = new TestMonster(registry, 4, NpcFixtures.Template(20583));
        attacker.SpawnMe(0, 0, 0);
        target.SpawnMe(100, 0, 0);
        target.SetHeading(0x8000);

        attacker.IsInFrontOf(target).Should().BeTrue();
        attacker.IsBehind(target).Should().BeFalse();
    }

    [Theory]
    [InlineData(0x2000)]
    [InlineData(0x4000)]
    [InlineData(0x6000)]
    public void A_target_turned_to_the_side_of_the_attacker_is_attacked_from_the_side(int heading)
    {
        var registry = WorldFixture.Create().Registry;
        var attacker = PlayerFixtures.Create(registry, 5, "Attacker");
        var target = new TestMonster(registry, 6, NpcFixtures.Template(20583));
        attacker.SpawnMe(0, 0, 0);
        target.SpawnMe(100, 0, 0);
        target.SetHeading(heading);

        AttackPositionOf(attacker, target).Should().Be(AttackPosition.Side);
    }

    [Fact]
    public void A_null_target_is_never_behind_or_in_front()
    {
        var registry = WorldFixture.Create().Registry;
        var attacker = PlayerFixtures.Create(registry, 7, "Attacker");

        attacker.IsBehind(null).Should().BeFalse();
        attacker.IsInFrontOf(null).Should().BeFalse();
    }

    private static AttackPosition AttackPositionOf(WorldObject from, WorldObject to) => Geometry.PositionOf(from, to);
}
