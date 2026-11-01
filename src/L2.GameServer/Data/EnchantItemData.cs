#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/EnchantItemData.java (the scrolls and the support items of EnchantItemData.xml, keyed by their item id; an entry whose item is missing or is not an enchant scroll is skipped, as the reference logs and goes on) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml.Linq;
using L2.Commons.Xml;
using L2.GameServer.Items;

namespace L2.GameServer.Data;

/// <summary>
/// The scrolls and the support items of <c>EnchantItemData.xml</c>. A scroll names the grade it enchants, the highest level it reaches and, optionally,
/// the items it takes; a support item adds its bonus rate to the scroll's chance.
/// </summary>
public sealed class EnchantItemData
{
    private static readonly HashSet<EtcItemType> ScrollTypes =
    [
        EtcItemType.ScrlEnchantWp, EtcItemType.ScrlEnchantAm,
        EtcItemType.BlessScrlEnchantWp, EtcItemType.BlessScrlEnchantAm,
        EtcItemType.AncientCrystalEnchantWp, EtcItemType.AncientCrystalEnchantAm,
    ];

    private static readonly HashSet<EtcItemType> SupportTypes = [EtcItemType.ScrlIncEnchantPropWp, EtcItemType.ScrlIncEnchantPropAm];

    private readonly IReadOnlyDictionary<int, EnchantScroll> _scrolls;
    private readonly IReadOnlyDictionary<int, EnchantSupportItem> _supports;

    private EnchantItemData(IReadOnlyDictionary<int, EnchantScroll> scrolls, IReadOnlyDictionary<int, EnchantSupportItem> supports)
    {
        _scrolls = scrolls;
        _supports = supports;
    }

    /// <summary>The number of scrolls.</summary>
    public int ScrollCount => _scrolls.Count;

    /// <summary>The number of support items.</summary>
    public int SupportCount => _supports.Count;

    /// <summary>Every scroll, in no particular order.</summary>
    public IEnumerable<EnchantScroll> Scrolls => _scrolls.Values;

    /// <summary>The scroll of an item id, or null when the item is not an enchant scroll.</summary>
    public EnchantScroll? Scroll(int itemId) => _scrolls.GetValueOrDefault(itemId);

    /// <summary>The support item of an item id, or null when the item is not one.</summary>
    public EnchantSupportItem? Support(int itemId) => _supports.GetValueOrDefault(itemId);

    /// <summary>An empty table, for a caller with no datapack.</summary>
    public static EnchantItemData Empty { get; } = new(new Dictionary<int, EnchantScroll>(), new Dictionary<int, EnchantSupportItem>());

    /// <summary>Reads the file. An entry whose item the datapack does not hold, or whose item is not of the entry's kind, is skipped.</summary>
    /// <exception cref="InvalidDataException">The file is malformed, or a scroll id is defined twice.</exception>
    public static EnchantItemData Load(string file, ItemTemplates items)
    {
        var root = DatapackXml.Load(file).Root ?? throw new InvalidDataException($"{file} has no root element.");
        var scrolls = new Dictionary<int, EnchantScroll>();
        var supports = new Dictionary<int, EnchantSupportItem>();
        foreach (var element in root.Elements())
        {
            var id = element.IntAttribute("id");
            if (element.Name.LocalName == "enchant")
            {
                if (items.Find(id) is not { } template || !ScrollTypes.Contains(template.EtcType))
                {
                    continue;
                }

                var scroll = new EnchantScroll(
                    id,
                    ItemGrades.Parse(element.StringAttribute("targetGrade", "")),
                    element.IntAttribute("maxEnchant", 65535),
                    element.DoubleAttribute("bonusRate", 0),
                    template.EtcType,
                    element.IntAttribute("scrollGroupId", 0));
                foreach (var item in element.Elements("item"))
                {
                    scroll.AddItem(item.IntAttribute("id"), item.IntAttribute("altScrollGroupId", -1));
                }

                if (!scrolls.TryAdd(id, scroll))
                {
                    throw new InvalidDataException($"{file}: the scroll {id} is defined twice.");
                }
            }
            else if (element.Name.LocalName == "support")
            {
                if (items.Find(id) is not { } template || !SupportTypes.Contains(template.EtcType))
                {
                    continue;
                }

                var support = new EnchantSupportItem(
                    id,
                    ItemGrades.Parse(element.StringAttribute("targetGrade", "")),
                    element.IntAttribute("maxEnchant", 65535),
                    element.DoubleAttribute("bonusRate", 0),
                    template.EtcType);
                if (!supports.TryAdd(id, support))
                {
                    throw new InvalidDataException($"{file}: the support item {id} is defined twice.");
                }
            }
        }

        return new EnchantItemData(scrolls, supports);
    }
}
