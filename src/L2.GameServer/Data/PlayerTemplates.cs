#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/PlayerTemplateData.java (the static block of each template: the six base attributes) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml;
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Data;

/// <summary>
/// The base attributes of a class, from the <c>staticData</c> block of its template, with its base walk and run speed and its collision of each sex.
/// The level-up gains and the creation points are read by the milestones that use them.
/// </summary>
public sealed record PlayerTemplate(
    int ClassId,
    int Strength,
    int Dexterity,
    int Constitution,
    int Intelligence,
    int Wittiness,
    int Mentality,
    int Walk,
    int Run,
    int SwimWalk,
    int SwimRun,
    Collision CollisionMale,
    Collision CollisionFemale);

/// <summary>The radius and the height of a body, in units. The client uses them to stand a body on the ground.</summary>
public sealed record Collision(double Radius, double Height);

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
        var root = DatapackXml.Load(path).Root ?? throw new InvalidDataException($"{path} has no root element.");
        var staticData = root.Element("staticData") ?? throw new InvalidDataException($"{path} has no staticData block.");
        var moveSpeed = staticData.Element("baseMoveSpd") ?? throw new InvalidDataException($"{path} has no baseMoveSpd block.");
        return new PlayerTemplate(
            ClassId: ReadInt(root, "classId", path),
            Strength: ReadInt(staticData, "baseSTR", path),
            Dexterity: ReadInt(staticData, "baseDEX", path),
            Constitution: ReadInt(staticData, "baseCON", path),
            Intelligence: ReadInt(staticData, "baseINT", path),
            Wittiness: ReadInt(staticData, "baseWIT", path),
            Mentality: ReadInt(staticData, "baseMEN", path),
            Walk: ReadInt(moveSpeed, "walk", path),
            Run: ReadInt(moveSpeed, "run", path),
            SwimWalk: ReadInt(moveSpeed, "slowSwim", path),
            SwimRun: ReadInt(moveSpeed, "fastSwim", path),
            CollisionMale: ReadCollision(staticData, "collisionMale", path),
            CollisionFemale: ReadCollision(staticData, "collisionFemale", path));
    }

    private static int ReadInt(XElement parent, string name, string path) => XmlConvert.ToInt32(ReadText(parent, name, path));

    private static Collision ReadCollision(XElement parent, string name, string path)
    {
        var element = parent.Element(name) ?? throw new InvalidDataException($"{path}: no {name} element.");
        return new Collision(
            XmlConvert.ToDouble(ReadText(element, "radius", path)),
            XmlConvert.ToDouble(ReadText(element, "height", path)));
    }

    private static string ReadText(XElement parent, string name, string path) =>
        parent.Element(name)?.Value ?? throw new InvalidDataException($"{path}: no {name} element.");
}
