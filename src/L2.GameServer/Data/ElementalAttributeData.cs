#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/ElementalAttributeData.java (the elemental attribute items of
// ElementalAttributeData.xml, keyed by their item id; an entry whose item is missing is skipped, as the reference logs and goes on) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Xml;
using L2.GameServer.Items;
using L2.GameServer.Stats;

namespace L2.GameServer.Data;

/// <summary>One elemental attribute item: its id, the element it bestows and its kind, which decides the level it reaches.</summary>
public sealed record ElementalItem(int ItemId, int Element, ElementalItemType Type);

/// <summary>
/// The elemental items of <c>ElementalAttributeData.xml</c>: the stones, the rough ores, the crystals, the jewels and the energies, each with the element it
/// bestows. An entry whose item the datapack does not hold is skipped, as the reference logs it and goes on; an element or a kind the port does not know
/// refuses the file.
/// </summary>
public sealed class ElementalAttributeData
{
    private readonly IReadOnlyDictionary<int, ElementalItem> _items;

    private ElementalAttributeData(IReadOnlyDictionary<int, ElementalItem> items)
    {
        _items = items;
    }

    /// <summary>An empty table, for a caller with no datapack. It bestows nothing.</summary>
    public static ElementalAttributeData Empty { get; } = new(new Dictionary<int, ElementalItem>());

    /// <summary>The number of elemental items.</summary>
    public int Count => _items.Count;

    /// <summary>The elemental item of an item id, or null when the item bestows no element.</summary>
    public ElementalItem? Find(int itemId) => _items.GetValueOrDefault(itemId);

    /// <summary>The element an item bestows, or <see cref="Elements.None"/> when it bestows none.</summary>
    public int ElementOf(int itemId) => Find(itemId)?.Element ?? Elements.None;

    /// <summary>Reads the file. An entry whose item the datapack does not hold is skipped.</summary>
    /// <exception cref="InvalidDataException">The file is malformed, an element or a kind is not one the port knows, or an item id is defined twice.</exception>
    public static ElementalAttributeData Load(string file, ItemTemplates items)
    {
        var root = DatapackXml.Load(file).Root ?? throw new InvalidDataException($"{file} has no root element.");
        var elementalItems = new Dictionary<int, ElementalItem>();
        foreach (var element in root.Elements("item"))
        {
            var id = element.IntAttribute("id");
            if (items.Find(id) is null)
            {
                continue;
            }

            var elementName = element.StringAttribute("elemental");
            var elementId = Elementals.ElementOf(elementName);
            if (elementId == Elements.None)
            {
                throw new InvalidDataException($"{file}: item {id} has the element '{elementName}', which is not one the port knows.");
            }

            var type = ElementalItemTypes.Parse(element.StringAttribute("type"));
            if (!elementalItems.TryAdd(id, new ElementalItem(id, elementId, type)))
            {
                throw new InvalidDataException($"{file}: item {id} is defined twice.");
            }
        }

        return new ElementalAttributeData(elementalItems);
    }
}
