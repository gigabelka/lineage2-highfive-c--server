using System.Globalization;
using System.Xml.Linq;
using FluentAssertions;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.Integration.Tests.Support;
using Xunit;

namespace L2.Integration.Tests.Datapack;

/// <summary>
/// The game half's tables read from the trimmed datapack in the working tree. The datapack is tracked in commit <c>e099a85</c> (see docs/datapack-trim.md),
/// so these tests are skipped when <c>data/</c> is absent. The loaders of the other tables and their counts come with M4.
/// </summary>
public sealed class TrimmedDatapackTests
{
    [SkippableFact]
    public void The_experience_table_of_the_trimmed_datapack_reaches_level_85()
    {
        var root = Datapack();

        var data = GameData.Load(root);

        data.Experience.MaxLevel.Should().Be(85);
        data.Experience.ExpForLevel(2).Should().Be(68);
    }

    [SkippableFact]
    public void Every_starting_class_has_its_template_in_the_trimmed_datapack()
    {
        var root = Datapack();

        var templates = GameData.Load(root).Templates;

        foreach (var classId in new[] { 0, 10, 18, 25, 31, 38, 44, 49, 53 })
        {
            templates.Find(classId).Should().NotBeNull($"the starting class {classId} is offered at creation");
        }
    }

    [SkippableFact]
    public void Every_template_names_a_class_of_the_port_and_no_class_is_defined_twice()
    {
        var root = Datapack();

        // PlayerTemplates.Load refuses a class that two files define, so reaching the assertions means no duplicate.
        var templates = GameData.Load(root).Templates;

        templates.Count.Should().BeGreaterThan(0);
        foreach (var template in templates.All)
        {
            PlayerClasses.Find(template.ClassId).Should().NotBeNull($"template class {template.ClassId} must be a class of the port");
        }
    }

    [SkippableFact]
    public void Every_template_has_a_level_up_row_for_every_level_up_to_the_maximum()
    {
        var data = GameData.Load(Datapack());

        data.LevelUps.Count.Should().Be(data.Templates.Count, "each template has one level-up table");
        foreach (var template in data.Templates.All)
        {
            new Action(() => data.LevelUps.Get(template.ClassId, data.Experience.MaxLevel))
                .Should().NotThrow($"class {template.ClassId} has a row for every level");
        }
    }

    [SkippableFact]
    public void Artisan_has_the_gains_of_the_first_level_as_the_datapack_writes_them()
    {
        var data = GameData.Load(Datapack());

        data.LevelUps.Get(56, 1).Should().Be(new LevelUpGain(80.0f, 30.0f, 64.0f, 2.0f, 0.9f, 2.0f));
    }

    [SkippableFact]
    public void The_attribute_bonuses_have_a_row_for_every_value_a_template_names()
    {
        var data = GameData.Load(Datapack());

        data.StatBonus.Get(BaseStat.Constitution, 45).Should().Be(1.67, "the row of CON 45 in statBonus.xml");
        data.StatBonus.Get(BaseStat.Mentality, 27).Should().Be(1.31, "the row of MEN 27 in statBonus.xml");
        foreach (var template in data.Templates.All)
        {
            new Action(() => data.StatBonus.Get(BaseStat.Constitution, template.Constitution))
                .Should().NotThrow($"class {template.ClassId} has a CON the table covers");
            new Action(() => data.StatBonus.Get(BaseStat.Mentality, template.Mentality))
                .Should().NotThrow($"class {template.ClassId} has a MEN the table covers");
        }
    }

    /// <summary>
    /// The item loader looks for an item in the file of its hundred-id range. A file that holds an id outside its range, or an id the loader cannot
    /// find, would make that item vanish, so every item of the datapack is looked up by its id.
    /// </summary>
    [SkippableFact]
    public void Every_item_of_the_datapack_is_found_under_its_id_in_the_file_of_its_range()
    {
        var root = Datapack();
        var items = new ItemTemplates(Path.Combine(root, "data", "stats", "items"));

        var misplaced = new List<int>();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "data", "stats", "items"), "*.xml"))
        {
            var range = Path.GetFileNameWithoutExtension(file).Split('-');
            var first = int.Parse(range[0], CultureInfo.InvariantCulture);
            var last = int.Parse(range[1], CultureInfo.InvariantCulture);
            foreach (var element in XDocument.Load(file).Root!.Elements("item"))
            {
                var id = (int)element.Attribute("id")!;
                if (id < first || id > last || items.Find(id) is null)
                {
                    misplaced.Add(id);
                }
            }
        }

        misplaced.Should().BeEmpty("every item is in the file of its range, where the loader looks for it");
    }

    /// <summary>
    /// The worn items of a starting class must each find a free paperdoll slot, in the order of the file, or character creation would keep them in the
    /// inventory. The check follows the rule the creation uses.
    /// </summary>
    [SkippableFact]
    public void The_starting_equipment_of_every_starting_class_names_known_items_and_each_worn_one_finds_a_free_slot()
    {
        var data = GameData.Load(Datapack());

        foreach (var classId in StartingClassIds)
        {
            var taken = new HashSet<int>();
            foreach (var starter in data.InitialEquipment.For(classId))
            {
                var template = data.Items.Find(starter.ItemId);
                template.Should().NotBeNull($"class {classId} starts with item {starter.ItemId}, which the datapack must hold");
                if (!starter.Equipped || !template!.IsEquipable)
                {
                    continue;
                }

                var free = template.BodyPart.PaperdollSlots().Where(slot => !taken.Contains(slot)).ToList();
                free.Should().NotBeEmpty($"class {classId} wears item {starter.ItemId}, which needs a free slot");
                taken.Add(free[0]);
            }
        }
    }

    /// <summary>
    /// A character is created, respawns and restarts at the sandbox point, and combat is impossible inside a peace zone (PLAN.md, M3d and M7). So the point
    /// must lie in no peace zone the trimmed datapack ships. Every peace zone of the datapack is a polygon, and the check covers polygons only.
    /// </summary>
    [SkippableFact]
    public void The_sandbox_start_point_is_inside_no_peace_zone_of_the_trimmed_datapack()
    {
        var zones = PeaceZones(Datapack()).ToList();

        zones.Should().NotBeEmpty("the datapack has peace zones, so the check means something");
        zones.Where(zone => zone.Contains(SandboxStart.X, SandboxStart.Y, SandboxStart.Z))
            .Select(zone => zone.Name)
            .Should().BeEmpty("the sandbox start point is outside every peace zone");
    }

    /// <summary>The polygon check of the test above must find a point that a peace zone does contain, or its answer means nothing.</summary>
    [SkippableFact]
    public void The_peace_zone_check_finds_the_centre_of_a_known_peace_zone()
    {
        var zone = PeaceZones(Datapack()).Single(candidate => candidate.Name == "cleft_peace_zone1");
        var centreX = (int)zone.Nodes.Average(node => node.X);
        var centreY = (int)zone.Nodes.Average(node => node.Y);

        zone.Contains(centreX, centreY, 0).Should().BeTrue("the centre of the zone is inside it, at a height the zone covers");
    }

    private static readonly (int X, int Y, int Z) SandboxStart = (82512, 148649, -3495);

    /// <summary>Every <c>PeaceZone</c> of the zone files, with its polygon and its height range.</summary>
    private static IEnumerable<PeaceZone> PeaceZones(string root)
    {
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "data", "zones"), "*.xml").Order(StringComparer.Ordinal))
        {
            foreach (var zone in XDocument.Load(file).Descendants("zone").Where(zone => (string?)zone.Attribute("type") == "PeaceZone"))
            {
                var shape = (string?)zone.Attribute("shape");
                if (shape != "NPoly")
                {
                    throw new InvalidDataException($"{file}: peace zone {(string?)zone.Attribute("name")} has the shape {shape}, which the check does not cover.");
                }

                var nodes = zone.Elements("node")
                    .Select(node => ((int)node.Attribute("X")!, (int)node.Attribute("Y")!))
                    .ToList();
                yield return new PeaceZone(
                    (string?)zone.Attribute("name") ?? string.Empty,
                    nodes,
                    (int)zone.Attribute("minZ")!,
                    (int)zone.Attribute("maxZ")!);
            }
        }
    }

    /// <summary>A peace zone as a polygon of the zone files. <see cref="Contains"/> is the ray test: a point is inside when a ray from it to the right crosses the edges an odd number of times.</summary>
    private sealed record PeaceZone(string Name, IReadOnlyList<(int X, int Y)> Nodes, int MinZ, int MaxZ)
    {
        public bool Contains(int x, int y, int z)
        {
            if (z < MinZ || z > MaxZ)
            {
                return false;
            }

            var inside = false;
            for (int i = 0, j = Nodes.Count - 1; i < Nodes.Count; j = i++)
            {
                var (xi, yi) = Nodes[i];
                var (xj, yj) = Nodes[j];
                if ((yi > y) != (yj > y) && x < (double)(xj - xi) * (y - yi) / (yj - yi) + xi)
                {
                    inside = !inside;
                }
            }

            return inside;
        }
    }

    private static readonly int[] StartingClassIds = [0, 10, 18, 25, 31, 38, 44, 49, 53];

    private static string Datapack()
    {
        var root = RepositoryRoot.Value;
        Skip.IfNot(
            Directory.Exists(Path.Combine(root, "data", "stats", "players")),
            "The trimmed datapack is not in the working tree (data/stats/players is missing).");
        return root;
    }
}
