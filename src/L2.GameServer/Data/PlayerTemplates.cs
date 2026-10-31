#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/PlayerTemplateData.java (the static block of each template: the six base attributes) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml;
using System.Xml.Linq;

namespace L2.GameServer.Data;

/// <summary>
/// The base attributes of a class, from the <c>staticData</c> block of its template. The level-up gains, the creation points and the collision
/// are read by the milestones that use them.
/// </summary>
public sealed record PlayerTemplate(int ClassId, int Strength, int Dexterity, int Constitution, int Intelligence, int Wittiness, int Mentality);

/// <summary>
/// The player templates of <c>stats/players/templates/**</c>, keyed by class id. A class id that two files define is refused at load, so each
/// class has exactly one template.
/// </summary>
public sealed class PlayerTemplates
{
    private readonly Dictionary<int, PlayerTemplate> _byClassId;

    private PlayerTemplates(Dictionary<int, PlayerTemplate> byClassId) => _byClassId = byClassId;

    /// <summary>The number of templates loaded.</summary>
    public int Count => _byClassId.Count;

    /// <summary>Every template loaded, in no particular order.</summary>
    public IReadOnlyCollection<PlayerTemplate> All => _byClassId.Values;

    /// <summary>The template of a class, or null when the datapack has none for it.</summary>
    public PlayerTemplate? Find(int classId) => _byClassId.GetValueOrDefault(classId);

    /// <summary>Reads every <c>.xml</c> file under <paramref name="directory"/>, in path order, so a load is repeatable.</summary>
    /// <exception cref="InvalidDataException">A file is malformed, or two files define the same class.</exception>
    public static PlayerTemplates Load(string directory)
    {
        var byClassId = new Dictionary<int, PlayerTemplate>();
        foreach (var path in Directory.EnumerateFiles(directory, "*.xml", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var template = ReadTemplate(path);
            if (!byClassId.TryAdd(template.ClassId, template))
            {
                throw new InvalidDataException($"{path}: class {template.ClassId} is already defined by another template.");
            }
        }

        return new PlayerTemplates(byClassId);
    }

    private static PlayerTemplate ReadTemplate(string path)
    {
        var root = XDocument.Load(path).Root ?? throw new InvalidDataException($"{path} has no root element.");
        var staticData = root.Element("staticData") ?? throw new InvalidDataException($"{path} has no staticData block.");
        return new PlayerTemplate(
            ClassId: ReadInt(root, "classId", path),
            Strength: ReadInt(staticData, "baseSTR", path),
            Dexterity: ReadInt(staticData, "baseDEX", path),
            Constitution: ReadInt(staticData, "baseCON", path),
            Intelligence: ReadInt(staticData, "baseINT", path),
            Wittiness: ReadInt(staticData, "baseWIT", path),
            Mentality: ReadInt(staticData, "baseMEN", path));
    }

    private static int ReadInt(XElement parent, string name, string path)
    {
        var value = parent.Element(name)?.Value ?? throw new InvalidDataException($"{path}: no {name} element.");
        return XmlConvert.ToInt32(value);
    }
}
