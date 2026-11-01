using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using L2.GameServer.Zones;
using Xunit;

namespace L2.GameServer.Tests.Zones;

/// <summary>
/// The lair of a boss. A character that enters it without being admitted is teleported out: to the point the zone names, or to the town point the world
/// gives. A monster is not teleported. The admission rule of the reference is kept, and the port has no entry that admits anyone yet.
/// </summary>
public sealed class BossZoneTests
{
    private static readonly Location Town = new(900, 900, 0);

    [Fact]
    public void A_character_that_enters_a_boss_lair_unadmitted_is_teleported_to_the_town_point()
    {
        var zone = new BossZone(1, Box(), Town);
        var fixture = World(zone);
        var intruder = Character(fixture, "Intruder");

        intruder.SpawnMe(0, 0, 0);

        intruder.X.Should().Be(Town.X);
        intruder.Y.Should().Be(Town.Y);
        zone.IsCharacterInside(intruder).Should().BeFalse("the character is outside the lair after the teleport");
    }

    [Fact]
    public void The_point_that_the_zone_names_is_used_before_the_town_point()
    {
        var zone = new BossZone(1, Box(), Town);
        zone.SetParameter("oustX", "-900").Should().BeTrue();
        zone.SetParameter("oustY", "-900").Should().BeTrue();
        zone.SetParameter("oustZ", "10").Should().BeTrue("the zone uses its point only when all three of its coordinates are set");
        var fixture = World(zone);
        var intruder = Character(fixture, "Intruder");

        intruder.SpawnMe(0, 0, 0);

        intruder.X.Should().Be(-900);
        intruder.Y.Should().Be(-900);
    }

    [Fact]
    public void A_monster_in_a_boss_lair_is_not_teleported()
    {
        var zone = new BossZone(1, Box(), Town);
        var fixture = World(zone);
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));

        monster.SpawnMe(0, 0, 0);

        monster.X.Should().Be(0);
        monster.Y.Should().Be(0);
        zone.IsCharacterInside(monster).Should().BeTrue("the zone holds every creature of its target, and only a character is refused");
    }

    [Fact]
    public void A_character_admitted_without_a_re_entry_time_is_refused_and_taken_off_the_list()
    {
        var zone = new BossZone(1, Box(), Town);
        var fixture = World(zone);
        var intruder = Character(fixture, "Admitted");
        zone.AllowPlayer(intruder.ObjectId);

        intruder.SpawnMe(0, 0, 0);

        intruder.X.Should().Be(Town.X, "the reference refuses an admission with no re-entry time once the restart window has passed");
        zone.PlayersAllowed.Should().BeEmpty();
    }

    private static WorldFixture World(params ZoneType[] zones) => WorldFixture.Create(zones: new ZoneManager(zones));

    private static ZoneCuboid Box(int half = 500) => new(-half, half, -half, half, -100, 100);

    private static Player Character(WorldFixture fixture, string name) =>
        PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), name);
}
