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

        data.LevelUps.Get(56, 1).Should().Be(new LevelUpGain(80.0f, 30.0f, 64.0f));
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
