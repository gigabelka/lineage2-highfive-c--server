using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Combat;
using L2.GameServer.Instances;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using L2.GameServer.Zones;
using Xunit;

namespace L2.GameServer.Tests.Zones;

/// <summary>
/// The membership of the creatures in the zones: a creature enters a zone when it spawns or moves into its shape, and leaves it when it moves out or is
/// removed from the world. The flags a zone sets are counted, the peace flag keeps an attack from a character, and the zone's target, level, state and
/// instance decide whom it affects.
/// </summary>
public sealed class ZoneMembershipTests
{
    [Fact]
    public void A_character_that_spawns_inside_a_peace_zone_holds_the_peace_flag()
    {
        var zone = new PeaceZone(1, Box(), Modes());
        var fixture = World(zone);
        var player = Character(fixture, "Inside");

        player.SpawnMe(0, 0, 0);

        player.IsInsideZone(ZoneId.Peace).Should().BeTrue();
        zone.IsCharacterInside(player).Should().BeTrue();
    }

    [Fact]
    public void A_character_that_walks_out_of_a_zone_loses_its_flag_and_its_place_in_the_zone()
    {
        var zone = new PeaceZone(1, Box(), Modes());
        var fixture = World(zone);
        var player = Character(fixture, "Walker");
        player.SpawnMe(0, 0, 0);

        player.SetXyz(1000, 0, 0);

        player.IsInsideZone(ZoneId.Peace).Should().BeFalse();
        zone.IsCharacterInside(player).Should().BeFalse();
    }

    [Fact]
    public void A_move_of_less_than_100_units_is_not_checked_until_the_creature_has_moved_100_units_from_its_last_check()
    {
        var zone = new PeaceZone(1, Box(), Modes());
        var fixture = World(zone);
        var player = Character(fixture, "Edge");
        player.SpawnMe(450, 0, 0);

        player.SetXyz(520, 0, 0);
        player.IsInsideZone(ZoneId.Peace).Should().BeTrue("the creature is 70 units from its last check, which is under the 100 the reference allows");

        player.SetXyz(560, 0, 0);
        player.IsInsideZone(ZoneId.Peace).Should().BeFalse("the creature is 110 units from its last check");
    }

    [Fact]
    public void A_flag_set_by_two_zones_stays_until_both_are_left()
    {
        var large = new PeaceZone(1, Box(500), Modes());
        var small = new PeaceZone(2, new ZoneCuboid(-100, 100, -100, 100, -100, 100), Modes());
        var fixture = World(large, small);
        var player = Character(fixture, "Overlap");
        player.SpawnMe(0, 0, 0);

        player.SetXyz(300, 0, 0);
        player.IsInsideZone(ZoneId.Peace).Should().BeTrue("the large zone still holds the character");

        player.SetXyz(600, 0, 0);
        player.IsInsideZone(ZoneId.Peace).Should().BeFalse();
    }

    [Fact]
    public void A_zone_that_spans_several_index_cells_is_found_in_each_of_them()
    {
        var zone = new PeaceZone(1, new ZoneCuboid(-5000, 5000, -100, 100, -100, 100), Modes());
        var fixture = World(zone);
        var player = Character(fixture, "Far");

        player.SpawnMe(4000, 0, 0);

        player.IsInsideZone(ZoneId.Peace).Should().BeTrue();
    }

    [Fact]
    public void Two_characters_in_a_peace_zone_cannot_attack_each_other()
    {
        var fixture = World(new PeaceZone(1, Box(), Modes()));
        var attacker = Character(fixture, "Attacker");
        var target = Character(fixture, "Target");
        attacker.SpawnMe(0, 0, 0);
        target.SpawnMe(30, 0, 0);

        AttackFlow.Start(attacker, target).Refusal.Should().Be(AttackRefusal.PeaceZone);
    }

    [Fact]
    public void A_monster_is_not_kept_from_a_character_by_a_peace_zone()
    {
        var fixture = World(new PeaceZone(1, Box(), Modes()));
        var player = Character(fixture, "Target");
        var monster = Mob(fixture);
        player.SpawnMe(0, 0, 0);
        monster.SpawnMe(30, 0, 0);

        AttackFlow.Start(monster, player).Refusal.Should().NotBe(AttackRefusal.PeaceZone, "a peace zone keeps apart two playable creatures only");
    }

    [Fact]
    public void A_no_pvp_zone_keeps_two_characters_apart_as_a_peace_zone_does()
    {
        var fixture = World(new NoPvPZone(1, Box(), Modes()));
        var attacker = Character(fixture, "Attacker");
        var target = Character(fixture, "Target");
        attacker.SpawnMe(0, 0, 0);
        target.SpawnMe(30, 0, 0);

        attacker.IsInsideZone(ZoneId.NoPvp).Should().BeTrue();
        AttackFlow.Start(attacker, target).Refusal.Should().Be(AttackRefusal.PeaceZone);
    }

    [Fact]
    public void A_peace_zone_in_mode_2_sets_no_flag_and_allows_the_attack()
    {
        var fixture = World(new PeaceZone(1, Box(), new ZoneSettings(ZoneSettings.NoPeaceFlags)));
        var attacker = Character(fixture, "Attacker");
        var target = Character(fixture, "Target");
        attacker.SpawnMe(0, 0, 0);
        target.SpawnMe(30, 0, 0);

        attacker.IsInsideZone(ZoneId.Peace).Should().BeFalse();
        AttackFlow.Start(attacker, target).Refusal.Should().NotBe(AttackRefusal.PeaceZone);
    }

    [Fact]
    public void A_zone_that_forbids_a_shop_sets_the_no_store_flag_while_a_character_is_inside()
    {
        var zone = new PeaceZone(1, Box(), Modes());
        zone.SetParameter("allowStore", "false").Should().BeTrue();
        var fixture = World(zone);
        var player = Character(fixture, "Shopper");

        player.SpawnMe(0, 0, 0);

        player.IsInsideZone(ZoneId.NoStore).Should().BeTrue();
    }

    [Fact]
    public void A_zone_affects_only_characters_within_its_level_range()
    {
        var zone = new ArenaZone(1, Box());
        zone.SetParameter("affectedLvlMax", "5").Should().BeTrue();
        var fixture = World(zone);
        var low = Character(fixture, "Low", level: 1);
        var high = Character(fixture, "High", level: 10);

        low.SpawnMe(0, 0, 0);
        high.SpawnMe(10, 0, 0);

        low.IsInsideZone(ZoneId.Pvp).Should().BeTrue();
        high.IsInsideZone(ZoneId.Pvp).Should().BeFalse();
    }

    [Fact]
    public void A_zone_that_is_disabled_by_default_affects_nothing_until_it_is_enabled()
    {
        var zone = new TownZone(1, Box());
        zone.SetParameter("default_enabled", "false").Should().BeTrue();
        var fixture = World(zone);
        var player = Character(fixture, "Visitor");

        player.SpawnMe(0, 0, 0);

        zone.Enabled.Should().BeFalse();
        player.IsInsideZone(ZoneId.Town).Should().BeFalse();
    }

    [Fact]
    public void A_zone_that_targets_npcs_leaves_the_characters_alone()
    {
        var zone = new PeaceZone(1, Box(), Modes());
        zone.SetParameter("targetClass", "Npc").Should().BeTrue();
        var fixture = World(zone);
        var player = Character(fixture, "Visitor");
        var monster = Mob(fixture);

        player.SpawnMe(0, 0, 0);
        monster.SpawnMe(10, 0, 0);

        player.IsInsideZone(ZoneId.Peace).Should().BeFalse();
        monster.IsInsideZone(ZoneId.Peace).Should().BeTrue();
    }

    [Fact]
    public void A_zone_of_an_instance_template_affects_nothing_in_an_instance_and_everything_in_the_shared_world()
    {
        var zone = new TownZone(1, Box());
        zone.SetParameter("instanceId", "5").Should().BeTrue();
        var fixture = World(zone);
        fixture.Registry.AddInstance(new InstanceWorld(300000, pvp: false, exitLocation: null));
        var shared = Character(fixture, "Shared");
        var inside = Character(fixture, "Instanced");

        shared.SpawnMe(0, 0, 0);
        inside.SpawnMe(0, 0, 0, instanceId: 300000);

        shared.IsInsideZone(ZoneId.Town).Should().BeTrue("the port has no instance templates, so no instance matches the zone");
        inside.IsInsideZone(ZoneId.Town).Should().BeFalse();
    }

    [Fact]
    public void A_character_that_leaves_the_world_leaves_every_zone()
    {
        var zone = new PeaceZone(1, Box(), Modes());
        var fixture = World(zone);
        var player = Character(fixture, "Leaver");
        player.SpawnMe(0, 0, 0);

        player.DecayMe();

        player.IsInsideZone(ZoneId.Peace).Should().BeFalse();
        zone.IsCharacterInside(player).Should().BeFalse();
    }

    [Fact]
    public void A_no_restart_zone_sets_the_flag_on_a_character_and_not_on_a_monster()
    {
        var fixture = World(new NoRestartZone(1, Box()));
        var player = Character(fixture, "Stuck");
        var monster = Mob(fixture);

        player.SpawnMe(0, 0, 0);
        monster.SpawnMe(10, 0, 0);

        player.IsInsideZone(ZoneId.NoRestart).Should().BeTrue();
        monster.IsInsideZone(ZoneId.NoRestart).Should().BeFalse("the flag is for characters only");
    }

    [Fact]
    public void A_town_zone_reads_its_town_and_sets_the_town_flag()
    {
        var zone = new TownZone(1, Box());
        zone.SetParameter("townId", "3").Should().BeTrue();
        var fixture = World(zone);
        var player = Character(fixture, "Townsman");

        player.SpawnMe(0, 0, 0);

        zone.TownId.Should().Be(3);
        player.IsInsideZone(ZoneId.Town).Should().BeTrue();
    }

    [Fact]
    public void A_condition_zone_sets_only_the_flags_its_parameters_name()
    {
        var zone = new ConditionZone(1, Box());
        zone.SetParameter("NoBookmark", "true").Should().BeTrue();
        var fixture = World(zone);
        var player = Character(fixture, "Walker");

        player.SpawnMe(0, 0, 0);

        player.IsInsideZone(ZoneId.NoBookmark).Should().BeTrue();
        player.IsInsideZone(ZoneId.NoItemDrop).Should().BeFalse();
    }

    [Fact]
    public void A_parameter_the_zone_does_not_read_is_reported_as_unknown()
    {
        var zone = new ArenaZone(1, Box());

        zone.SetParameter("affectedRace", "1").Should().BeFalse("the race of a zone's characters is not read by the port");
    }

    private static WorldFixture World(params ZoneType[] zones) => WorldFixture.Create(zones: new ZoneManager(zones));

    private static ZoneCuboid Box(int half = 500) => new(-half, half, -half, half, -100, 100);

    private static ZoneSettings Modes(int mode = 0) => new(mode);

    private static Player Character(WorldFixture fixture, string name, int level = 1) =>
        PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), name, level: level);

    private static TestMonster Mob(WorldFixture fixture) =>
        new(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
}
