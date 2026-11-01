#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/EnchantItemGroupsData.java (the chance groups and the scroll groups of EnchantItemGroups.xml, and the lookup of an item's chance table; the over-enchant maximum is not read because the port has no item scan) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Xml.Linq;
using L2.Commons.Xml;
using L2.GameServer.Items;

namespace L2.GameServer.Data;

/// <summary>
/// The two tables of <c>EnchantItemGroups.xml</c>: the chance of each enchant level for an item group, and the scroll groups that say which item group an
/// item falls in for a scroll. The reference loads them together and the port keeps the same shape.
/// </summary>
public sealed class EnchantItemGroups
{
    private readonly IReadOnlyDictionary<string, EnchantItemGroup> _itemGroups;
    private readonly IReadOnlyDictionary<int, EnchantScrollGroup> _scrollGroups;

    private EnchantItemGroups(IReadOnlyDictionary<string, EnchantItemGroup> itemGroups, IReadOnlyDictionary<int, EnchantScrollGroup> scrollGroups)
    {
        _itemGroups = itemGroups;
        _scrollGroups = scrollGroups;
    }

    /// <summary>The number of item groups.</summary>
    public int ItemGroupCount => _itemGroups.Count;

    /// <summary>The number of scroll groups.</summary>
    public int ScrollGroupCount => _scrollGroups.Count;

    /// <summary>The item group with the name, or null when the file has none.</summary>
    public EnchantItemGroup? ItemGroup(string name) => _itemGroups.GetValueOrDefault(name);

    /// <summary>The scroll group with the id, or null when the file has none.</summary>
    public EnchantScrollGroup? ScrollGroup(int id) => _scrollGroups.GetValueOrDefault(id);

    /// <summary>The item group the item falls in for a scroll group: the first rate that takes the item names its group.</summary>
    public EnchantItemGroup? GroupFor(ItemTemplate item, int scrollGroupId) =>
        ScrollGroup(scrollGroupId)?.RateFor(item) is { } rate ? ItemGroup(rate.GroupName) : null;

    /// <summary>Reads the file.</summary>
    /// <exception cref="InvalidDataException">The file is malformed, a name or id is defined twice, or a range or a slot is not one the datapack names.</exception>
    public static EnchantItemGroups Load(string file)
    {
        var root = DatapackXml.Load(file).Root ?? throw new InvalidDataException($"{file} has no root element.");
        var itemGroups = new Dictionary<string, EnchantItemGroup>(StringComparer.Ordinal);
        var scrollGroups = new Dictionary<int, EnchantScrollGroup>();
        foreach (var element in root.Elements())
        {
            if (element.Name.LocalName == "enchantRateGroup")
            {
                var group = ReadItemGroup(element, file);
                if (!itemGroups.TryAdd(group.Name, group))
                {
                    throw new InvalidDataException($"{file}: the item group {group.Name} is defined twice.");
                }
            }
            else if (element.Name.LocalName == "enchantScrollGroup")
            {
                var id = element.IntAttribute("id");
                var rates = element.Elements("enchantRate").Select(rate => ReadRateItem(rate, file)).ToList();
                if (!scrollGroups.TryAdd(id, new EnchantScrollGroup(id, rates)))
                {
                    throw new InvalidDataException($"{file}: the scroll group {id} is defined twice.");
                }
            }
        }

        return new EnchantItemGroups(itemGroups, scrollGroups);
    }

    private static EnchantItemGroup ReadItemGroup(XElement element, string file)
    {
        var name = element.StringAttribute("name");
        var chances = new List<EnchantChance>();
        foreach (var current in element.Elements("current"))
        {
            var range = current.StringAttribute("enchant");
            var (min, max) = ParseRange(range, file);
            chances.Add(new EnchantChance(min, max, current.DoubleAttribute("chance")));
        }

        return new EnchantItemGroup(name, chances);
    }

    private static EnchantRateItem ReadRateItem(XElement element, string file)
    {
        var rate = new EnchantRateItem(element.StringAttribute("group"));
        foreach (var item in element.Elements("item"))
        {
            if (item.Attribute("slot") is { } slot)
            {
                var bodyPart = BodyParts.FromName(slot.Value)
                    ?? throw new InvalidDataException($"{file}: the rate item names the slot {slot.Value}, which the port does not know.");
                rate.AddSlot(bodyPart);
            }

            if (item.Attribute("magicWeapon") is { } magicWeapon)
            {
                rate.SetMagicWeapon(bool.Parse(magicWeapon.Value));
            }

            if (item.Attribute("itemId") is { } itemId)
            {
                rate.AddItem(int.Parse(itemId.Value, CultureInfo.InvariantCulture));
            }
        }

        return rate;
    }

    /// <summary>An <c>enchant</c> attribute: one level, or a range <c>min-max</c>.</summary>
    private static (int Min, int Max) ParseRange(string range, string file)
    {
        var parts = range.Split('-', 2);
        if (parts.Length == 2
            && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var min)
            && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var max))
        {
            return (min, max);
        }

        if (parts.Length == 1 && int.TryParse(range, NumberStyles.Integer, CultureInfo.InvariantCulture, out var level))
        {
            return (level, level);
        }

        throw new InvalidDataException($"{file}: the enchant range '{range}' is not a level or a min-max range.");
    }
}
