#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/DocumentSkill.java (the reading of a skill element into its base levels, its enchant routes and the effects of each level) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Documents;

/// <summary>
/// Reads one file of <c>data/stats/skills</c>. A skill has one level for each of its <c>levels</c>. Each enchant route that its groups give adds one
/// level per enchant step: route 1 numbers its levels from 101, route 2 from 201, and so on to route 8 from 801. An enchant level that gives none of
/// a block's effects takes that block from the last base level, as the reference does.
/// </summary>
/// <remarks>
/// The reference writes eight copies of the route loop. The port has one loop over the routes, which reads the same blocks and sets the same keys.
/// A <c>conditions</c> block is read wherever it is among the children of its effects block; the reference reads it only as the first node, and no
/// effects block in the datapack holds one.
/// </remarks>
public sealed class SkillDocument : DocumentBase
{
    private const int MaxEnchantRoutes = 8;
    private const int RouteLevelStep = 100;

    /// <summary>The effects blocks, by name, with the scope their effects go to. A null scope is the plain <c>effects</c> block.</summary>
    private static readonly Dictionary<string, EffectScope?> BlockScopes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["effects"] = null,
        ["startEffects"] = EffectScope.Start,
        ["channelingEffects"] = EffectScope.Channeling,
        ["pveEffects"] = EffectScope.Pve,
        ["pvpEffects"] = EffectScope.Pvp,
        ["endEffects"] = EffectScope.End,
        ["selfEffects"] = EffectScope.Self,
    };

    private readonly IEnchantSkillGroups _enchantGroups;

    /// <param name="filePath">The skill file to read.</param>
    /// <param name="enchantGroups">The enchant groups the file's routes refer to.</param>
    public SkillDocument(string filePath, IEnchantSkillGroups enchantGroups)
        : base(filePath)
    {
        _enchantGroups = enchantGroups;
    }

    /// <summary>Reads the skills of the file. A root that is a <c>list</c> holds the skills; a root that is one <c>skill</c> is that skill.</summary>
    /// <exception cref="InvalidDataException">A skill does not match the dialect, or names an enchant group that the datapack does not have.</exception>
    public IReadOnlyList<SkillDefinition> Read()
    {
        var root = DatapackXml.Load(FilePath).Root ?? throw new InvalidDataException($"{FilePath} has no root element.");
        if (IsElement(root, "skill"))
        {
            return [ReadSkill(root)];
        }

        if (!IsElement(root, "list"))
        {
            return [];
        }

        return root.Elements().Where(child => IsElement(child, "skill")).Select(ReadSkill).ToList();
    }

    private SkillDefinition ReadSkill(XElement element)
    {
        ClearTables();
        var id = element.IntAttribute("id");
        var name = element.StringAttribute("name");
        var levels = element.IntAttribute("levels");
        var routes = ReadEnchantRoutes(element, id);
        foreach (var table in element.Elements().Where(child => IsElement(child, "table")))
        {
            ParseTable(table);
        }

        var builds = ReadBaseLevels(element, id, name, levels);
        foreach (var route in routes)
        {
            builds.AddRange(ReadRouteLevels(element, id, name, levels, route));
        }

        foreach (var build in builds)
        {
            ReadEffects(element, build, levels, routes);
        }

        var templates = builds.Select(build => build.ToTemplate(id, name)).ToList();
        return new SkillDefinition(id, name, levels, routes, templates);
    }

    /// <summary>The enchant routes the skill's <c>enchantGroupN</c> attributes name, with the steps each group gives.</summary>
    private List<EnchantRoute> ReadEnchantRoutes(XElement element, int id)
    {
        var routes = new List<EnchantRoute>();
        for (var route = 1; route <= MaxEnchantRoutes; route++)
        {
            var attributeName = $"enchantGroup{route}";
            if (element.Attribute(attributeName) is null)
            {
                continue;
            }

            var group = element.IntAttribute(attributeName);
            var steps = _enchantGroups.GroupSize(group) ?? throw new InvalidDataException(
                $"{XmlElementExtensions.Location(element)}: the skill {id} names the enchant group {group}, which the datapack does not have.");
            routes.Add(new EnchantRoute(route, group, steps));
        }

        return routes;
    }

    /// <summary>The base levels: each child of the skill that is a value, read at the level it belongs to.</summary>
    private List<LevelBuild> ReadBaseLevels(XElement element, int id, string name, int levels)
    {
        var builds = new List<LevelBuild>();
        for (var index = 0; index < levels; index++)
        {
            var level = index + 1;
            var set = NewLevelSet(id, level, name);
            foreach (var child in element.Elements())
            {
                if (IsBaseValueSkipped(child))
                {
                    continue;
                }

                if (IsElement(child, "set"))
                {
                    ParseBeanSet(child, set, level);
                }
                else if (child.Attribute("levelValues") is not null)
                {
                    ParseInlineLevelTable(child, set, level, 0);
                }
                else
                {
                    ParseElementValue(child, set, level);
                }
            }

            builds.Add(new LevelBuild(level, 0, index, set));
        }

        return builds;
    }

    /// <summary>The levels of one enchant route. Each step's values are read at the step's own level, and the stat values at the base level count.</summary>
    private List<LevelBuild> ReadRouteLevels(XElement element, int id, string name, int levels, EnchantRoute route)
    {
        var builds = new List<LevelBuild>();
        for (var step = 0; step < route.Levels; step++)
        {
            var level = route.Route * RouteLevelStep + step + 1;
            var set = NewLevelSet(id, level, name);
            foreach (var child in element.Elements())
            {
                if (IsRouteValueSkipped(child, route.Route))
                {
                    continue;
                }

                if (IsElement(child, "set"))
                {
                    ParseBeanSet(child, set, levels);
                }
                else if (IsElement(child, $"enchant{route.Route}"))
                {
                    ParseBeanSet(child, set, step + 1);
                }
                else if (!EndsWithEffects(child))
                {
                    if (child.Attribute($"subLevel{route.Route}Values") is not null)
                    {
                        ParseInlineLevelTable(child, set, step + 1, route.Route);
                    }
                    else
                    {
                        ParseElementValue(child, set, levels);
                    }
                }
            }

            builds.Add(new LevelBuild(level, route.Route, step, set));
        }

        return builds;
    }

    /// <summary>
    /// Reads the conditions and effects of one level. A base level reads the plain blocks. An enchant level reads its route's blocks, and a block that
    /// the route does not give is taken from the last base level, with the level's own number for the values it reads.
    /// </summary>
    private void ReadEffects(XElement element, LevelBuild build, int levels, IReadOnlyList<EnchantRoute> routes)
    {
        var context = new ParseContext(build.Level, build.TableIndex);
        if (build.Route == 0)
        {
            foreach (var child in element.Elements())
            {
                ReadBlock(child, build, context);
            }

            return;
        }

        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var child in element.Elements())
        {
            if (IsElement(child, $"enchant{build.Route}conditions"))
            {
                found.Add("conditions");
                AddCondition(build, ParseConditionBlock(child, context));
            }
            else if (RouteBlockSuffix(child, build.Route) is { } suffix)
            {
                found.Add(suffix);
                AddEffects(build, ParseBody(child, context, inEffect: false), BlockScopes[suffix]);
            }
        }

        var fallback = new ParseContext(build.Level, levels - 1);
        foreach (var child in element.Elements())
        {
            if (!found.Contains("conditions") && IsElement(child, "conditions"))
            {
                AddCondition(build, ParseConditionBlock(child, fallback));
            }
            else if (BlockScopes.TryGetValue(child.Name.LocalName, out var scope) && !found.Contains(child.Name.LocalName))
            {
                AddEffects(build, ParseBody(child, fallback, inEffect: false), scope);
            }
        }
    }

    /// <summary>Reads one child of a base level: its <c>conditions</c> block, or one of its effects blocks.</summary>
    private void ReadBlock(XElement child, LevelBuild build, ParseContext context)
    {
        if (IsElement(child, "conditions"))
        {
            AddCondition(build, ParseConditionBlock(child, context));
        }
        else if (BlockScopes.TryGetValue(child.Name.LocalName, out var scope))
        {
            AddEffects(build, ParseBody(child, context, inEffect: false), scope);
        }
    }

    private static void AddCondition(LevelBuild build, ConditionBlock? block)
    {
        if (block is not null)
        {
            build.Conditions.Add(block);
        }
    }

    /// <summary>
    /// Attaches the effects of a block to the level. A block with a scope puts them there. A plain block puts them in <see cref="EffectScope.Passive"/>
    /// when the skill is passive, and in <see cref="EffectScope.General"/> otherwise.
    /// </summary>
    private static void AddEffects(LevelBuild build, DocumentBase.TemplateBody body, EffectScope? scope)
    {
        var target = scope ?? (build.Set.Get("operateType") == "P" ? EffectScope.Passive : EffectScope.General);
        foreach (var effect in body.Effects)
        {
            if (!build.Effects.TryGetValue(target, out var effects))
            {
                effects = [];
                build.Effects.Add(target, effects);
            }

            effects.Add(effect);
        }
    }

    /// <summary>The suffix of a block that belongs to route <paramref name="route"/>, such as <c>startEffects</c> for <c>enchant1startEffects</c>.</summary>
    private static string? RouteBlockSuffix(XElement child, int route)
    {
        var prefix = $"enchant{route}";
        var name = child.Name.LocalName;
        if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var suffix = name[prefix.Length..];
        return BlockScopes.ContainsKey(suffix) ? suffix : null;
    }

    /// <summary>Whether a base level skips the child: a table, a block of an enchant route, a block of effects, or the skill's conditions.</summary>
    private static bool IsBaseValueSkipped(XElement child) =>
        IsElement(child, "table") || StartsWithEnchant(child) || EndsWithEffects(child) || IsElement(child, "conditions");

    /// <summary>Whether an enchant route skips the child: a table, the conditions, or another route's element.</summary>
    private static bool IsRouteValueSkipped(XElement child, int route) =>
        IsElement(child, "table") || IsElement(child, "conditions") || (StartsWithEnchant(child) && !IsElement(child, $"enchant{route}"));

    private static bool StartsWithEnchant(XElement child) => child.Name.LocalName.StartsWith("enchant", StringComparison.OrdinalIgnoreCase);

    private static bool EndsWithEffects(XElement child) => child.Name.LocalName.EndsWith("effects", StringComparison.OrdinalIgnoreCase);

    private static StatSet NewLevelSet(int id, int level, string name)
    {
        var set = new StatSet();
        set.Set("skill_id", id.ToString(CultureInfo.InvariantCulture));
        set.Set("level", level.ToString(CultureInfo.InvariantCulture));
        set.Set("name", name);
        return set;
    }

    /// <summary>One level as it is being read: its number, its route, the table index it reads, its set, and the effects and conditions it gets.</summary>
    private sealed class LevelBuild
    {
        public LevelBuild(int level, int route, int tableIndex, StatSet set)
        {
            Level = level;
            Route = route;
            TableIndex = tableIndex;
            Set = set;
        }

        public int Level { get; }

        public int Route { get; }

        public int TableIndex { get; }

        public StatSet Set { get; }

        public List<ConditionBlock> Conditions { get; } = [];

        public Dictionary<EffectScope, List<EffectTemplate>> Effects { get; } = [];

        public SkillTemplate ToTemplate(int id, string name)
        {
            var effects = Effects.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<EffectTemplate>)pair.Value);
            return new SkillTemplate(id, name, Level, Route, Set, Conditions, effects);
        }
    }
}
