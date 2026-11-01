using System.Xml.Linq;
using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Sandbox;
using L2.GameServer.World;
using L2.GameServer.Zones;
using L2.Integration.Tests.Support;
using Xunit;

namespace L2.Integration.Tests.Datapack;

/// <summary>
/// The zones of the trimmed datapack (PLAN.md, M7): every zone of the files loads with its type, the counts agree with the files, the zones that are
/// disabled by default are disabled, and the sandbox start point lies inside no loaded peace zone. The counts are read from the files, not written here,
/// so a changed file changes the expectation with it. The tests are skipped when <c>data/</c> is absent.
/// </summary>
public sealed class ZoneDatapackTests
{
    private static readonly string ZonesDirectory = Path.Combine(RepositoryRoot.Value, "data", "zones");

    [SkippableFact]
    public void Every_zone_in_the_files_loads_with_its_type()
    {
        Skip.IfNot(Directory.Exists(ZonesDirectory), "The trimmed datapack is not in the working tree (data/ is missing).");
        var fileZones = FileZones();

        var zones = Load();

        zones.Count.Should().Be(fileZones.Count, "no two zones of the datapack share an id");
        foreach (var (type, count) in fileZones.GroupBy(zone => zone.Type).Select(group => (group.Key, group.Count())))
        {
            zones.All.Count(zone => zone.GetType().Name == type).Should().Be(count, $"every {type} of the files loads as one");
        }
    }

    [SkippableFact]
    public void The_zones_disabled_by_default_are_loaded_disabled()
    {
        Skip.IfNot(Directory.Exists(ZonesDirectory), "The trimmed datapack is not in the working tree (data/ is missing).");
        var disabledInFiles = FileZones().Count(zone => zone.DisabledByDefault);

        var zones = Load();

        zones.All.Count(zone => !zone.Enabled).Should().Be(disabledInFiles);
        disabledInFiles.Should().BeGreaterThan(0, "the datapack names zones that start disabled");
    }

    [SkippableFact]
    public void The_sandbox_start_point_lies_inside_no_loaded_peace_zone()
    {
        Skip.IfNot(Directory.Exists(ZonesDirectory), "The trimmed datapack is not in the working tree (data/ is missing).");
        var sandbox = SandboxConfig.From(IniConfigReader.Parse(string.Empty));

        var peace = Load().OfType<PeaceZone>()
            .Where(zone => zone.Form.IsInside(sandbox.StartPoint.X, sandbox.StartPoint.Y, sandbox.StartPoint.Z))
            .Select(zone => zone.Id)
            .ToList();

        peace.Should().BeEmpty("a peace zone at the start point would stop the combat of the milestones that need it");
    }

    [SkippableFact]
    public void The_castle_damage_zones_of_the_files_load_with_their_castle_id()
    {
        Skip.IfNot(Directory.Exists(ZonesDirectory), "The trimmed datapack is not in the working tree (data/ is missing).");
        var castleZonesInFiles = FileZones().Count(zone => zone.CastleId > 0);

        var zones = Load();

        zones.OfType<DamageZone>().Count(zone => zone.CastleId > 0).Should().Be(castleZonesInFiles);
    }

    private static ZoneManager Load() => ZoneManager.Load(
        ZonesDirectory,
        ZoneSettings.From(IniConfigReader.Parse(string.Empty)),
        new Location(82512, 148649, -3495),
        new Microsoft.Extensions.Logging.Abstractions.NullLogger<ZoneManager>());

    /// <summary>The zones as the files write them, read without the port's loader, so the counts are an independent check.</summary>
    private static List<FileZone> FileZones()
    {
        var zones = new List<FileZone>();
        foreach (var file in Directory.EnumerateFiles(ZonesDirectory, "*.xml"))
        {
            var root = XDocument.Load(file).Root!;
            if (root.Attribute("enabled")?.Value == "false")
            {
                continue;
            }

            foreach (var zone in root.Elements("zone"))
            {
                var disabled = zone.Elements("stat").Any(stat => stat.Attribute("name")?.Value == "default_enabled" && stat.Attribute("val")?.Value == "false");
                var castle = zone.Elements("stat").FirstOrDefault(stat => stat.Attribute("name")?.Value == "castleId")?.Attribute("val")?.Value;
                zones.Add(new FileZone(zone.Attribute("type")!.Value, disabled, int.TryParse(castle, out var castleId) ? castleId : 0));
            }
        }

        return zones;
    }

    /// <summary>One zone as the file writes it: its type, whether it starts disabled, and its castle.</summary>
    private sealed record FileZone(string Type, bool DisabledByDefault, int CastleId);
}
