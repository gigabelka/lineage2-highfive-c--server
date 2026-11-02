#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/ArmorSetData.java (the pieces of a set, and the skills a complete set gives) and
// entity/actor/Player.java (the check that the set is worn) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml.Linq;
using L2.Commons.Xml;
using L2.GameServer.Characters;
using L2.GameServer.Data;

namespace L2.GameServer.Items;

/// <summary>
/// An armour set of the datapack: the item ids of each paperdoll slot the set names, the shield it may name, the skills it gives when it is complete, the
/// skills that need the shield, the skills that need every part enchanted to +6, and the attribute bonuses of its elements.
/// <para>
/// The shield is not a part of the completeness check, as the reference's <c>containAll</c> does not read it: a set with a shield gives its ordinary skills
/// without the shield, and its shield skills only while the shield is worn.
/// </para>
/// </summary>
public sealed class ArmorSetRules
{
    private static readonly (string Element, int Slot)[] BodySlots =
    [
        ("chest", Paperdoll.Chest),
        ("legs", Paperdoll.Legs),
        ("head", Paperdoll.Head),
        ("gloves", Paperdoll.Gloves),
        ("feet", Paperdoll.Feet),
    ];

    private readonly IReadOnlyDictionary<int, int[]> _parts;
    private readonly int[] _shield;

    private ArmorSetRules(int id, IReadOnlyDictionary<int, int[]> parts, int[] shield, IReadOnlyList<SetSkill> skills,
        IReadOnlyList<SetSkill> shieldSkills, IReadOnlyList<SetSkill> enchant6Skills, IReadOnlyDictionary<BaseStat, int> bonuses)
    {
        Id = id;
        _parts = parts;
        _shield = shield;
        Skills = skills;
        ShieldSkills = shieldSkills;
        Enchant6Skills = enchant6Skills;
        Bonuses = bonuses;
    }

    /// <summary>A skill of a set and its level.</summary>
    public sealed record SetSkill(int Id, int Level);

    /// <summary>The id of the set in the datapack.</summary>
    public int Id { get; }

    /// <summary>Whether the set names a shield among its parts.</summary>
    public bool HasShieldPart => _shield.Length > 0;

    /// <summary>The skills a complete set gives to the character that wears it.</summary>
    public IReadOnlyList<SetSkill> Skills { get; }

    /// <summary>The skills a complete set gives while its shield is worn.</summary>
    public IReadOnlyList<SetSkill> ShieldSkills { get; }

    /// <summary>The skills a complete set gives while every part it names is enchanted to +6 or more.</summary>
    public IReadOnlyList<SetSkill> Enchant6Skills { get; }

    /// <summary>The attribute bonuses of the set, keyed by the attribute they change.</summary>
    public IReadOnlyDictionary<BaseStat, int> Bonuses { get; }

    /// <summary>Reads a set of the datapack. A piece or a skill element without its id is malformed, and the loader of the datapack refuses it.</summary>
    public static ArmorSetRules From(ArmorSet set)
    {
        var source = set.Source;
        var parts = new Dictionary<int, int[]>();
        foreach (var (element, slot) in BodySlots)
        {
            var ids = source.Elements(element).Select(piece => piece.IntAttribute("id")).ToArray();
            if (ids.Length > 0)
            {
                parts.Add(slot, ids);
            }
        }

        var bonuses = new Dictionary<BaseStat, int>();
        foreach (var (element, attribute) in new[]
        {
            ("str", BaseStat.Strength), ("dex", BaseStat.Dexterity), ("con", BaseStat.Constitution),
            ("int", BaseStat.Intelligence), ("wit", BaseStat.Wittiness), ("men", BaseStat.Mentality),
        })
        {
            if (source.Elements(element).LastOrDefault() is { } bonus)
            {
                bonuses[attribute] = bonus.IntAttribute("val");
            }
        }

        return new ArmorSetRules(
            set.Id,
            parts,
            source.Elements("shield").Select(piece => piece.IntAttribute("id")).ToArray(),
            source.Elements("skill").Select(ReadSkill).ToList(),
            source.Elements("shield_skill").Select(ReadSkill).ToList(),
            source.Elements("enchant6skill").Select(ReadSkill).ToList(),
            bonuses);
    }

    /// <summary>
    /// Whether the set is complete with the given worn items: each part the set names has one of its items worn. The shield is not a part of this check.
    /// A set that names no part is never complete.
    /// </summary>
    public bool IsComplete(IReadOnlyCollection<ItemTemplate> worn)
    {
        if (_parts.Count == 0)
        {
            return false;
        }

        return _parts.Values.All(ids => worn.Any(template => ids.Contains(template.Id)));
    }

    /// <summary>Whether the set's shield, when it names one, is among the worn items.</summary>
    public bool IsShieldWorn(IReadOnlyCollection<ItemTemplate> worn) => HasShieldPart && worn.Any(template => _shield.Contains(template.Id));

    /// <summary>Whether the chest of the set is the one worn, which is how the reference finds the set whose attribute bonuses apply.</summary>
    public bool ContainsChest(int itemId) => _parts.TryGetValue(Paperdoll.Chest, out var ids) && ids.Contains(itemId);

    /// <summary>
    /// Whether every part the set names is worn at an enchant level of +6 or more, as the reference's <c>isEnchanted6</c> checks. The shield is not read.
    /// </summary>
    public bool IsEnchanted6(IReadOnlyCollection<ItemInstance> worn)
    {
        if (_parts.Count == 0)
        {
            return false;
        }

        foreach (var (slot, ids) in _parts)
        {
            var item = worn.FirstOrDefault(candidate => candidate.IsEquipped && candidate.Slot == slot && ids.Contains(candidate.Template.Id));
            if (item is null || item.EnchantLevel < 6)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The bonus the set gives to an attribute, or zero when it changes none.</summary>
    public int Bonus(BaseStat attribute) => Bonuses.GetValueOrDefault(attribute);

    private static SetSkill ReadSkill(XElement element) => new(element.IntAttribute("id"), element.IntAttribute("level"));
}
