#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/NpcData.java (the load of the NPC files, the base ones and the custom ones, into a table keyed by id; the fields the port reads now) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Data;

/// <summary>
/// One NPC template of <c>stats/npcs</c>: its id, name, type and level. <see cref="Source"/> is the element, which the typed readers of M5 (stats) and
/// M7 (AI and drops) read; M4 loads and identifies the templates and keeps the rest for them.
/// </summary>
public sealed record NpcTemplate(int Id, string Name, string Type, int Level, XElement Source)
{
    /// <summary>The clans the template names in its AI clan list, such as ORC or ALL. A template with no clan list names none.</summary>
    public IReadOnlySet<string> Clans { get; } = ReadClans(Source);

    /// <summary>The race the template writes in its <c>race</c> element, which a race condition reads. A template with none is <see cref="CreatureRace.None"/>.</summary>
    public CreatureRace Race { get; } = ReadRace(Source);

    /// <summary>The skills of the template's <c>skillList</c>: the passives that shape its stats and the active ones its intelligence may use.</summary>
    public IReadOnlyList<(int Id, int Level)> Skills { get; } = ReadSkills(Source);

    /// <summary>The radius of the body, from the template's <c>collision</c> element. Zero when the template names none.</summary>
    public double CollisionRadius { get; } = ReadCollision(Source, "radius");

    /// <summary>The height of the body, from the template's <c>collision</c> element. Zero when the template names none.</summary>
    public double CollisionHeight { get; } = ReadCollision(Source, "height");

    private static double ReadCollision(XElement source, string dimension)
    {
        var text = source.Element("collision")?.Element(dimension)?.Attribute("normal")?.Value;
        return text is null ? 0 : double.Parse(text, CultureInfo.InvariantCulture);
    }

    private static HashSet<string> ReadClans(XElement source)
    {
        var clans = source.Element("ai")?.Element("clanList")?.Elements("clan") ?? Enumerable.Empty<XElement>();
        return new HashSet<string>(clans.Select(clan => clan.Value.Trim()));
    }

    private static CreatureRace ReadRace(XElement source)
    {
        var text = source.Element("race")?.Value.Trim();
        return text is null ? CreatureRace.None : CreatureRaces.Datapack.Parse(text);
    }

    private static List<(int Id, int Level)> ReadSkills(XElement source)
    {
        var skills = source.Element("skillList")?.Elements("skill") ?? Enumerable.Empty<XElement>();
        return skills.Select(skill => (skill.IntAttribute("id"), skill.IntAttribute("level", 1))).ToList();
    }
}

/// <summary>The NPC templates of the datapack, keyed by id. A custom template replaces the base one with the same id.</summary>
public sealed class NpcTemplates
{
    private readonly IReadOnlyDictionary<int, NpcTemplate> _templates;

    private NpcTemplates(IReadOnlyDictionary<int, NpcTemplate> templates)
    {
        _templates = templates;
    }

    /// <summary>The number of templates.</summary>
    public int Count => _templates.Count;

    /// <summary>Every template, in no particular order.</summary>
    public IEnumerable<NpcTemplate> All => _templates.Values;

    /// <summary>A table with no templates, for a world that is built without a datapack of NPCs.</summary>
    public static NpcTemplates Empty { get; } = new(new Dictionary<int, NpcTemplate>());

    /// <summary>The template with the id, or null when the datapack has none.</summary>
    public NpcTemplate? Find(int id) => _templates.GetValueOrDefault(id);

    /// <summary>Reads the NPC files at the top of <paramref name="npcsDirectory"/>, then the custom ones when <paramref name="customNpcs"/> is set.</summary>
    /// <exception cref="InvalidDataException">A file is malformed, or an id is defined twice in the same set of files.</exception>
    public static NpcTemplates Load(string npcsDirectory, bool customNpcs)
    {
        IReadOnlyList<string> custom = customNpcs ? DatapackFiles.Custom(npcsDirectory, recursive: true) : [];
        var templates = DatapackFiles.Overlay(DatapackFiles.Top(npcsDirectory), custom, ReadFile, "NPC template");
        return new NpcTemplates(templates);
    }

    private static IEnumerable<KeyValuePair<int, NpcTemplate>> ReadFile(string file)
    {
        var root = DatapackXml.Load(file).Root ?? throw new InvalidDataException($"{file} has no root element.");
        foreach (var element in root.Elements("npc"))
        {
            // The reference gives a template with no name a null name, and defaults its type and level, as NpcData.java does.
            var template = new NpcTemplate(
                element.IntAttribute("id"),
                element.StringAttribute("name", string.Empty),
                element.StringAttribute("type", "Folk"),
                element.IntAttribute("level", 85),
                element);
            yield return new KeyValuePair<int, NpcTemplate>(template.Id, template);
        }
    }
}
