using System.Xml;
using FluentAssertions;
using L2.GameServer.Data;
using L2.GameServer.Stats;
using L2.GameServer.Documents;
using L2.GameServer.Documents.Registries;
using L2.GameServer.Actors;
using L2.GameServer.Effects;
using L2.GameServer.Items;
using L2.Integration.Tests.Support;
using Xunit;

namespace L2.Integration.Tests.Datapack;

/// <summary>
/// The M4 exit criterion (PLAN.md): the trimmed datapack loads with its counts, the trainer's roster resolves, and every effect and condition name the data
/// uses is in the compile-time registries, as a stub or a real handler. The datapack is tracked in commit <c>e099a85</c> (see docs/datapack-trim.md), so the
/// tests are skipped when <c>data/</c> is absent.
/// </summary>
public sealed class DatapackRegistryTests
{
    /// <summary>The NPC ids the trainer's profiles and its mob roster use (PLAN.md, the trainer coordinates and roster).</summary>
    private static readonly int[] TrainerRoster = [20583, 20584, 20585, 20586, 20587, 22029, 22030];

    [SkippableFact]
    public void The_base_skill_files_hold_the_8136_skills_the_plan_counts()
    {
        var skills = Skills(customSkills: false);

        skills.SkillCount.Should().Be(8136, "PLAN.md counts the base skill files; the custom ones add 8 more");
    }

    [SkippableFact]
    public void The_trimmed_datapack_loads_the_counts_the_port_asserts()
    {
        var registries = Registries();

        ItemRegistry().Count.Should().Be(19200, "19,204 item elements are defined at the top of the files, and custom/ redefines four of them");
        registries.Skills.SkillCount.Should().Be(8144, "the base 8136 skills and the 8 that custom/ adds");
        registries.Skills.Count.Should().Be(65965, "every base and enchant level of every skill");
        registries.Npcs.Count.Should().Be(5310, "5,306 base templates and the 4 that custom/ adds");
        registries.Hennas.Count.Should().Be(180, "PLAN.md lists 180 hennas");
        registries.Pets.Count.Should().Be(49, "one pet template for each of the 49 pet files");
        registries.ArmorSets.Count.Should().Be(204, "the 204 armour sets at the top level of armorsets/");
        registries.Categories.Count.Should().Be(170, "the 170 categories of CategoryData.xml");
        registries.SkillTrees.Count.Should().Be(228, "the 228 trainers of SkillLearn.xml");
    }

    [SkippableFact]
    public void Every_trainer_roster_id_resolves_to_an_NPC_template()
    {
        var npcs = Registries().Npcs;

        TrainerRoster.Where(id => npcs.Find(id) is null).Should().BeEmpty("the trainer's profiles spawn these NPC ids");
    }

    [SkippableFact]
    public void Every_effect_and_condition_name_in_the_data_resolves_in_the_registries()
    {
        var registries = Registries();
        var usedEffects = new SortedSet<string>(StringComparer.Ordinal);
        var unknownEffects = new SortedSet<string>(StringComparer.Ordinal);
        var unknownConditions = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var template in AllSkillLevels(registries))
        {
            foreach (var effect in template.Effects.Values.SelectMany(effects => effects))
            {
                Visit(effect, usedEffects, unknownEffects, unknownConditions);
            }

            foreach (var block in template.Conditions)
            {
                CheckConditions(block.Condition, unknownConditions);
            }
        }

        foreach (var item in AllItems())
        {
            foreach (var block in item.Conditions)
            {
                CheckConditions(block.Condition, unknownConditions);
            }
        }

        unknownEffects.Should().BeEmpty("every effect name must be in EffectRegistry");
        unknownConditions.Should().BeEmpty("every condition name must be in ConditionRegistry");
        // The data writes 162 distinct name texts. One is the table reference #effectname1, which resolves to Buff and Stun, both written elsewhere,
        // so 161 names are used. The reference's four other handlers (ApplySkillEffects, BlockAction, CpHealOverTime, EnlargeAbnormalSlot) are unused.
        usedEffects.Count.Should().Be(161, "the data uses 161 effect names once the table reference is resolved");
        EffectRegistry.Count.Should().Be(165, "the reference has 165 effect handlers");
        ConditionRegistry.Count.Should().Be(91, "the reference's condition switches list 91 names");
    }

    /// <summary>
    /// The stub counter of M6d. A handler the table holds is a name of the registry; every other name is a stub, which throws when the effect is created, and
    /// the count of the stubs falls as each wave of M6d lands.
    /// </summary>
    [Fact]
    public void The_effect_handlers_are_names_of_the_registry_and_the_rest_are_counted_as_stubs()
    {
        EffectHandlers.Names.Should().OnlyContain(name => EffectRegistry.Find(name) != null);

        (EffectRegistry.Count - EffectHandlers.Count).Should().Be(105, "165 names less the 58 handlers of the three waves of M6d, the M7 wave, the Summon of M10a and the two restorations of M9c; the others are stubs until their waves");
    }

    private static string DatapackData()
    {
        var data = Path.Combine(RepositoryRoot.Value, "data");
        Skip.IfNot(Directory.Exists(data), "The trimmed datapack is not in the working tree (data/ is missing).");
        return data;
    }

    private static DatapackRegistries Registries() => new(DatapackData());

    [SkippableFact]
    public void Every_monster_template_has_a_stats_block_that_reads_as_base_values_and_the_roster_has_the_reference_numbers()
    {
        var npcs = Registries().Npcs;
        var failures = new List<string>();
        foreach (var template in npcs.All)
        {
            try
            {
                _ = NpcBaseStats.From(template);
            }
            catch (Exception exception) when (exception is InvalidDataException or FormatException or XmlException)
            {
                failures.Add($"{template.Id}: {exception.Message}");
            }
        }

        failures.Should().BeEmpty("every template must give its base values");
        var timakOrc = NpcBaseStats.From(npcs.Find(20583)!);
        timakOrc.PAtk.Should().BeApproximately(176.36077, 1e-9, "the physical attack written in the template");
        timakOrc.Strength.Should().Be(40);
        timakOrc.AttackType.Should().Be(WeaponType.Sword, "the template's type is SWORD");
        timakOrc.WalkSpeed.Should().Be(80);
    }

    [SkippableFact]
    public void Every_stat_name_in_the_data_is_a_statistic_of_the_stat_enum()
    {
        var registries = Registries();
        var used = new SortedSet<string>(StringComparer.Ordinal);
        var unknown = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var template in AllSkillLevels(registries))
        {
            foreach (var func in template.Effects.Values.SelectMany(effects => effects).SelectMany(effect => effect.Funcs))
            {
                CheckStat(func.Stat, used, unknown);
            }
        }

        foreach (var item in AllItems())
        {
            foreach (var func in item.Funcs)
            {
                CheckStat(func.Stat, used, unknown);
            }
        }

        unknown.Should().BeEmpty("every statistic name the data uses must be a Stat, so that the calculators can take it");
        used.Should().NotBeEmpty();
    }

    private static void CheckStat(string name, SortedSet<string> used, SortedSet<string> unknown)
    {
        used.Add(name);
        if (!StatNames.TryFromXmlName(name, out _))
        {
            unknown.Add(name);
        }
    }

    private static ItemTemplates ItemRegistry() => new(Path.Combine(DatapackData(), "stats", "items"));

    private static SkillRegistry Skills(bool customSkills) =>
        SkillRegistry.Load(Path.Combine(DatapackData(), "stats", "skills"), Registries().EnchantSkillGroups, customSkills);

    private static IEnumerable<SkillTemplate> AllSkillLevels(DatapackRegistries registries)
    {
        return Directory.EnumerateFiles(Path.Combine(DatapackData(), "stats", "skills"), "*.xml", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .SelectMany(file => new SkillDocument(file, registries.EnchantSkillGroups).Read())
            .SelectMany(definition => definition.Templates);
    }

    private static IEnumerable<ItemDefinition> AllItems()
    {
        return Directory.EnumerateFiles(Path.Combine(DatapackData(), "stats", "items"), "*.xml", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .SelectMany(file => new ItemDocument(file).Read());
    }

    private static void Visit(EffectTemplate effect, SortedSet<string> used, SortedSet<string> unknownEffects, SortedSet<string> unknownConditions)
    {
        used.Add(effect.Name);
        if (EffectRegistry.Find(effect.Name) is null)
        {
            unknownEffects.Add(effect.Name);
        }

        CheckConditions(effect.AttachCondition, unknownConditions);
        CheckConditions(effect.ApplyCondition, unknownConditions);
        foreach (var func in effect.Funcs)
        {
            CheckConditions(func.AttachCondition, unknownConditions);
            CheckConditions(func.ApplyCondition, unknownConditions);
        }
    }

    /// <summary>Adds every attribute check in the tree whose element and name the condition registry does not hold.</summary>
    private static void CheckConditions(ConditionNode? node, SortedSet<string> unknown)
    {
        switch (node)
        {
            case null:
                return;
            case ConditionAll all:
                foreach (var child in all.Conditions)
                {
                    CheckConditions(child, unknown);
                }

                return;
            case ConditionAny any:
                foreach (var child in any.Conditions)
                {
                    CheckConditions(child, unknown);
                }

                return;
            case ConditionNot not:
                CheckConditions(not.Condition, unknown);
                return;
            case ConditionCheck check:
                if (ConditionRegistry.Find(check.Scope, check.Name) is null)
                {
                    unknown.Add($"{check.Scope}/{check.Name}");
                }

                return;
        }
    }
}
