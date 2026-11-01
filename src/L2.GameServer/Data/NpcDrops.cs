#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/templates/NpcTemplate.java (the death drop of a template: a group gives at most one of its items, by its chance, and an item outside a group drops by its own chance) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Xml.Linq;
using L2.Commons.Util;
using L2.Commons.Xml;

namespace L2.GameServer.Data;

/// <summary>One item of a death drop: the item, and the count the roll gives, between the two counts.</summary>
/// <param name="ItemId">The item.</param>
/// <param name="Count">The number of the item the roll gives.</param>
public sealed record DropEntry(int ItemId, int Count);

/// <summary>
/// The death drop of a template, read from its <c>dropLists</c>. The roll of each group and of each item outside a group is the datapack's chance, in
/// percent. The reference's rates, its level-gap rule and its occurrence limit are not ported yet: the roll is the datapack's, as the rates are 1 in the
/// shipped configuration, and the level gap needs the experience of a character, which the port does not give yet.
/// </summary>
public sealed class NpcDropTable
{
    private readonly IReadOnlyList<DropGroup> _groups;
    private readonly IReadOnlyList<DropItem> _ungrouped;

    private NpcDropTable(IReadOnlyList<DropGroup> groups, IReadOnlyList<DropItem> ungrouped)
    {
        _groups = groups;
        _ungrouped = ungrouped;
    }

    /// <summary>A table with nothing to drop, for a template with no drop list.</summary>
    public static NpcDropTable Empty { get; } = new([], []);

    /// <summary>Reads the death drop of a template. The spoil list is not read here: sweeping is not ported.</summary>
    public static NpcDropTable From(NpcTemplate template)
    {
        var groups = new List<DropGroup>();
        var ungrouped = new List<DropItem>();
        foreach (var drop in template.Source.Element("dropLists")?.Elements("drop") ?? [])
        {
            foreach (var group in drop.Elements("group"))
            {
                groups.Add(new DropGroup(ParseChance(group), group.Elements("item").Select(ParseItem).ToList()));
            }

            ungrouped.AddRange(drop.Elements("item").Select(ParseItem));
        }

        return groups.Count == 0 && ungrouped.Count == 0 ? Empty : new NpcDropTable(groups, ungrouped);
    }

    /// <summary>Rolls the drop once. The items come in the order of the groups, then the items outside a group.</summary>
    public IReadOnlyList<DropEntry> Roll()
    {
        var result = new List<DropEntry>();
        foreach (var group in _groups)
        {
            if (Rnd.NextDouble() * 100 >= group.Chance)
            {
                continue;
            }

            var total = group.Items.Sum(item => item.Chance);
            var roll = Rnd.NextDouble() * total;
            var accumulated = 0d;
            foreach (var item in group.Items)
            {
                accumulated += item.Chance;
                if (roll < accumulated)
                {
                    result.Add(Entry(item));
                    break;
                }
            }
        }

        foreach (var item in _ungrouped)
        {
            if (Rnd.NextDouble() * 100 < item.Chance)
            {
                result.Add(Entry(item));
            }
        }

        return result;
    }

    private static DropEntry Entry(DropItem item) => new(item.ItemId, item.Min + Rnd.Get(item.Max - item.Min + 1));

    private static double ParseChance(XElement element) => double.Parse(element.StringAttribute("chance"), CultureInfo.InvariantCulture);

    private static DropItem ParseItem(XElement element) => new(
        element.IntAttribute("id"),
        element.IntAttribute("min", 1),
        element.IntAttribute("max", 1),
        ParseChance(element));

    private sealed record DropGroup(double Chance, IReadOnlyList<DropItem> Items);

    private sealed record DropItem(int ItemId, int Min, int Max, double Chance);
}
