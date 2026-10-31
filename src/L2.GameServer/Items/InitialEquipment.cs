#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/InitialEquipmentData.java and entity/item/holders/InitialEquipment.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml;
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Items;

/// <summary>One item a new character of a class starts with: its id, its count, and whether it is worn from the start.</summary>
public sealed record InitialItem(int ItemId, int Count, bool Equipped);

/// <summary>
/// The starting items of each class, from <c>stats/players/initialEquipment.xml</c>. A class with no entry starts with no items. Character creation
/// writes them as rows of the item table; the item layer reads the templates of the ids they name.
/// </summary>
public sealed class InitialEquipment
{
    private readonly Dictionary<int, IReadOnlyList<InitialItem>> _byClassId;

    private InitialEquipment(Dictionary<int, IReadOnlyList<InitialItem>> byClassId) => _byClassId = byClassId;

    /// <summary>The starting items of a class, in the file's order. The list is empty when the file has no entry for the class.</summary>
    public IReadOnlyList<InitialItem> For(int classId) => _byClassId.GetValueOrDefault(classId) ?? [];

    /// <exception cref="InvalidDataException">The file is malformed, or a class has two entries.</exception>
    public static InitialEquipment Load(string path)
    {
        var root = DatapackXml.Load(path).Root ?? throw new InvalidDataException($"{path} has no root element.");
        var byClassId = new Dictionary<int, IReadOnlyList<InitialItem>>();
        foreach (var equipment in root.Elements("equipment"))
        {
            var classId = XmlConvert.ToInt32(RequiredAttribute(equipment, "classId", path));
            var items = equipment.Elements("item").Select(item => ReadItem(item, path, classId)).ToList();
            if (!byClassId.TryAdd(classId, items))
            {
                throw new InvalidDataException($"{path}: class {classId} has two entries.");
            }
        }

        return new InitialEquipment(byClassId);
    }

    private static InitialItem ReadItem(XElement element, string path, int classId)
    {
        var itemId = XmlConvert.ToInt32(RequiredAttribute(element, "id", path));
        var count = XmlConvert.ToInt32(element.Attribute("count")?.Value ?? "1");
        if (count < 1)
        {
            throw new InvalidDataException($"{path}: class {classId} starts with {count} of item {itemId}; a count must be at least 1.");
        }

        var equipped = element.Attribute("equipped") is { } attribute && XmlConvert.ToBoolean(attribute.Value);
        return new InitialItem(itemId, count, equipped);
    }

    private static string RequiredAttribute(XElement element, string name, string path) =>
        element.Attribute(name)?.Value ?? throw new InvalidDataException($"{path}: an element has no {name} attribute.");
}
