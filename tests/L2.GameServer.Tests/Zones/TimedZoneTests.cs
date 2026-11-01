using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using L2.GameServer.Zones;
using Xunit;

namespace L2.GameServer.Tests.Zones;

/// <summary>
/// The zones with periodic work. A damage zone drains a character's HP and MP at its first run, after the initial delay, and then at each reuse; a castle's
/// damage zone never runs, because the port has no siege. An effect zone gives its skills to the characters inside, and holds the altered and danger flags.
/// </summary>
public sealed class TimedZoneTests
{
    /// <summary>The HP a second drains. A test character has 151 HP, so two runs of 50 leave it alive.</summary>
    private const int HpPerSecond = 50;

    [Fact]
    public void A_character_in_a_damage_zone_loses_its_hp_at_the_first_run_and_then_at_each_reuse()
    {
        var zone = new DamageZone(1, Box());
        zone.SetParameter("dmgHPSec", HpPerSecond.ToString(System.Globalization.CultureInfo.InvariantCulture)).Should().BeTrue();
        zone.SetParameter("initialDelay", "0").Should().BeTrue();
        zone.SetParameter("reuse", "1000").Should().BeTrue();
        var fixture = World(zone);
        var player = Character(fixture, "Burning");
        player.SpawnMe(0, 0, 0);
        player.CurrentHp = player.MaxHp;

        fixture.Step();
        player.CurrentHp.Should().Be(player.MaxHp - HpPerSecond, "the first run comes at once, and drains a second's worth");

        Step(fixture, 9);
        player.CurrentHp.Should().Be(player.MaxHp - HpPerSecond, "the next run is one second, which is ten ticks, after the first");

        Step(fixture, 1);
        player.CurrentHp.Should().Be(player.MaxHp - (2 * HpPerSecond));
    }

    [Fact]
    public void A_damage_zone_drains_mp_when_it_names_an_mp_rate()
    {
        var zone = new DamageZone(1, Box());
        zone.SetParameter("dmgHPSec", "0").Should().BeTrue();
        zone.SetParameter("dmgMPSec", "50").Should().BeTrue();
        zone.SetParameter("initialDelay", "0").Should().BeTrue();
        var fixture = World(zone);
        var player = Character(fixture, "Drained");
        player.SpawnMe(0, 0, 0);
        player.CurrentHp = player.MaxHp;
        player.CurrentMp = player.MaxMp;

        fixture.Step();

        player.CurrentMp.Should().Be(player.MaxMp - 50);
        player.CurrentHp.Should().Be(player.MaxHp, "the zone names no HP rate");
    }

    [Fact]
    public void A_monster_in_a_damage_zone_is_not_affected_by_it()
    {
        var zone = new DamageZone(1, Box());
        zone.SetParameter("initialDelay", "0").Should().BeTrue();
        var fixture = World(zone);
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        monster.SpawnMe(0, 0, 0);
        monster.CurrentHp = monster.MaxHp;

        Step(fixture, 3);

        monster.CurrentHp.Should().Be(monster.MaxHp, "a damage zone acts on playable creatures by default");
    }

    [Fact]
    public void A_castle_damage_zone_never_damages_because_no_siege_runs()
    {
        var zone = new DamageZone(1, Box());
        zone.SetParameter("castleId", "7").Should().BeTrue();
        zone.SetParameter("initialDelay", "0").Should().BeTrue();
        var fixture = World(zone);
        var player = Character(fixture, "Defender");
        player.SpawnMe(0, 0, 0);
        player.CurrentHp = player.MaxHp;

        Step(fixture, 12);

        player.CurrentHp.Should().Be(player.MaxHp);
    }

    [Fact]
    public void A_character_inside_a_damage_zone_leaves_the_task_when_it_leaves_the_zone()
    {
        var zone = new DamageZone(1, Box());
        zone.SetParameter("initialDelay", "0").Should().BeTrue();
        var fixture = World(zone);
        var player = Character(fixture, "Visitor");
        player.SpawnMe(0, 0, 0);
        fixture.Step();
        fixture.Registry.ZoneTasks.ActiveCount.Should().Be(1);

        player.SetXyz(1000, 0, 0);
        fixture.Step();

        fixture.Registry.ZoneTasks.ActiveCount.Should().Be(0, "a zone with no character inside has no work");
    }

    [Fact]
    public void An_effect_zone_gives_its_skill_to_the_characters_inside_and_holds_the_altered_and_danger_flags()
    {
        var skill = SkillFixtures.Level(
            4000,
            1,
            SkillFixtures.Values(("operateType", "T"), ("targetType", "SELF"), ("isMagic", "2"), ("hitTime", "500")),
            SkillFixtures.Scoped(EffectScope.General, SkillFixtures.Effect("Buff")));
        var zone = new EffectZone(1, Box());
        zone.SetParameter("skillIdLvl", "4000-1").Should().BeTrue();
        zone.SetParameter("initialDelay", "0").Should().BeTrue();
        zone.SetParameter("reuse", "1000").Should().BeTrue();
        var fixture = World(zone, new SkillTable((id, level) => id == 4000 && level == 1 ? skill : null, TestSkills.Default, new DatapackEffectFactory()));
        var player = Character(fixture, "Dancer");

        player.SpawnMe(0, 0, 0);
        fixture.Step();

        player.Effects.IsAffectedBySkill(4000).Should().BeTrue();
        player.IsInsideZone(ZoneId.Altered).Should().BeTrue();
        player.IsInsideZone(ZoneId.DangerArea).Should().BeTrue("the zone shows the danger icon by default");
    }

    [Fact]
    public void An_effect_zone_that_hides_its_danger_icon_sets_no_danger_flag()
    {
        var zone = new EffectZone(1, Box());
        zone.SetParameter("showDangerIcon", "false").Should().BeTrue();
        var fixture = World(zone);
        var player = Character(fixture, "Quiet");

        player.SpawnMe(0, 0, 0);

        player.IsInsideZone(ZoneId.Altered).Should().BeTrue();
        player.IsInsideZone(ZoneId.DangerArea).Should().BeFalse();
    }

    [Fact]
    public void The_skill_list_of_an_effect_zone_keeps_the_pairs_that_read_and_drops_the_rest()
    {
        var zone = new EffectZone(1, Box());

        zone.SetParameter("skillIdLvl", "4000-1;4001-2;bad;4002-x").Should().BeTrue();

        zone.Skills.Should().BeEquivalentTo(new Dictionary<int, int> { [4000] = 1, [4001] = 2 });
    }

    private static WorldFixture World(params ZoneType[] zones) => WorldFixture.Create(zones: new ZoneManager(zones));

    private static WorldFixture World(ZoneType zone, SkillTable table) => WorldFixture.Create(zones: new ZoneManager([zone]), skillTable: table);

    private static ZoneCuboid Box(int half = 500) => new(-half, half, -half, half, -100, 100);

    private static Player Character(WorldFixture fixture, string name) =>
        PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), name);

    private static void Step(WorldFixture fixture, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            fixture.Step();
        }
    }
}
