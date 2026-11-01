using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using L2.GameServer.Zones;
using Xunit;

namespace L2.GameServer.Tests.Zones;

/// <summary>
/// The loader of the zone files, on small files written for each test. A zone of a type, a shape or a parameter the port does not know is reported and
/// left out, and the rest of its file loads; a file that is disabled is skipped; a zone without an id gets one from 300000 up; a later zone with the same id
/// replaces the earlier one.
/// </summary>
public sealed class ZoneManagerLoadTests
{
    private static readonly Location Town = new(0, 0, 0);

    [Fact]
    public void A_file_loads_each_shape_and_type_and_reports_what_it_does_not_read()
    {
        var directory = WriteFiles(("a.xml", """
            <list enabled="true">
              <zone id="10" name="peace" type="PeaceZone" shape="Cuboid" minZ="-100" maxZ="100">
                <node X="0" Y="0" />
                <node X="100" Y="100" />
              </zone>
              <zone id="11" type="TownZone" shape="NPoly" minZ="-100" maxZ="100">
                <node X="0" Y="0" />
                <node X="100" Y="0" />
                <node X="50" Y="100" />
                <stat name="townId" val="4" />
                <stat name="unknownThing" val="1" />
              </zone>
              <zone type="ArenaZone" shape="Cylinder" minZ="-100" maxZ="100" rad="50">
                <node X="500" Y="500" />
              </zone>
              <zone id="12" type="NoSuchZone" shape="Cuboid" minZ="-100" maxZ="100">
                <node X="0" Y="0" />
                <node X="1" Y="1" />
              </zone>
              <zone id="13" type="DamageZone" shape="Triangle" minZ="0" maxZ="1" />
            </list>
            """));
        var logger = new RecordingLogger<ZoneManager>();

        var zones = ZoneManager.Load(directory, new ZoneSettings(0), Town, logger);

        zones.Count.Should().Be(3, "the unknown type and the unknown shape are left out");
        zones.Find(10).Should().BeOfType<PeaceZone>();
        zones.Find(10)!.Name.Should().Be("peace");
        ((TownZone)zones.Find(11)!).TownId.Should().Be(4);
        zones.Find(300000).Should().BeOfType<ArenaZone>("a zone with no id takes the first dynamic id");
        zones.Find(12).Should().BeNull();
        zones.Find(13).Should().BeNull();
        logger.Messages.Should().Contain(message => message.Contains("unknownThing"), "a parameter the port does not read is reported");
        logger.Messages.Should().Contain(message => message.Contains("NoSuchZone"), "a zone type the port does not implement is reported");
        logger.Messages.Should().Contain(message => message.Contains("Triangle"), "a shape that is not valid is reported");
    }

    [Fact]
    public void A_list_that_is_disabled_is_skipped()
    {
        var directory = WriteFiles(("off.xml", """
            <list enabled="false">
              <zone id="20" type="PeaceZone" shape="Cuboid" minZ="-100" maxZ="100">
                <node X="0" Y="0" />
                <node X="100" Y="100" />
              </zone>
            </list>
            """));

        var zones = ZoneManager.Load(directory, new ZoneSettings(0), Town, new RecordingLogger<ZoneManager>());

        zones.Count.Should().Be(0);
    }

    [Fact]
    public void A_later_zone_with_the_same_id_replaces_the_earlier_one()
    {
        var directory = WriteFiles(
            ("a.xml", """
                <list enabled="true">
                  <zone id="30" type="PeaceZone" shape="Cuboid" minZ="-100" maxZ="100"><node X="0" Y="0" /><node X="100" Y="100" /></zone>
                </list>
                """),
            ("b.xml", """
                <list enabled="true">
                  <zone id="30" type="ArenaZone" shape="Cuboid" minZ="-100" maxZ="100"><node X="0" Y="0" /><node X="100" Y="100" /></zone>
                </list>
                """));

        var zones = ZoneManager.Load(directory, new ZoneSettings(0), Town, new RecordingLogger<ZoneManager>());

        zones.Count.Should().Be(1);
        zones.Find(30).Should().BeOfType<ArenaZone>();
    }

    [Fact]
    public void A_respawn_zone_keeps_the_race_points_it_names()
    {
        var directory = WriteFiles(("r.xml", """
            <list enabled="true">
              <zone id="40" type="RespawnZone" shape="Cuboid" minZ="-100" maxZ="100">
                <node X="0" Y="0" />
                <node X="100" Y="100" />
                <race name="HUMAN" point="race_point" />
                <race name="DARK_ELF" point="other_point" />
              </zone>
            </list>
            """));

        var zone = (RespawnZone)ZoneManager.Load(directory, new ZoneSettings(0), Town, new RecordingLogger<ZoneManager>()).Find(40)!;

        zone.RacePoints.Should().BeEquivalentTo(new Dictionary<string, string> { ["HUMAN"] = "race_point", ["DARK_ELF"] = "other_point" });
    }

    [Fact]
    public void The_peace_mode_is_read_from_general_ini()
    {
        ZoneSettings.From(IniConfigReader.Parse("PeaceZoneMode = 2")).PeaceZoneMode.Should().Be(ZoneSettings.NoPeaceFlags);
        ZoneSettings.From(IniConfigReader.Parse(string.Empty)).PeaceZoneMode.Should().Be(0, "the shipped mode is 0");
    }

    private static string WriteFiles(params (string Name, string Content)[] files)
    {
        var directory = Directory.CreateTempSubdirectory("l2-zone-files-").FullName;
        foreach (var (name, content) in files)
        {
            File.WriteAllText(Path.Combine(directory, name), content);
        }

        return directory;
    }
}
