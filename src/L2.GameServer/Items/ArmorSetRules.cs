#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/ArmorSetData.java (the pieces of a set, and the skills a complete set gives) and entity/actor/Player.java (the check that the set is worn) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml.Linq;
using L2.Commons.Xml;
using L2.GameServer.Data;

namespace L2.GameServer.Items;

/// <summary>
/// An armour set of the datapack, read for the check of the worn pieces: the item ids of each part the set names, and the skills it gives when it is
/// complete. A part the set does not name needs nothing; a part it names needs one worn item of its list. The shield skills apply while the set is complete
/// and has a shield part. The skills that depend on the enchant (the set's <c>enchant6skill</c>) and the attribute bonuses of its <c>str</c> and <c>con</c>
/// elements are not applied yet: they come with the enchanting (M9b) and with the attributes.
/// </summary>
public sealed class ArmorSetRules
{
    private static readonly string[] BodyParts = ["chest", "legs", "head", "gloves", "feet"];

    private readonly IReadOnlyList<int[]> _requiredParts;

    private ArmorSetRules(int id, IReadOnlyList<int[]> requiredParts, bool hasShieldPart, IReadOnlyList<SetSkill> skills, IReadOnlyList<SetSkill> shieldSkills)
    {
        Id = id;
        _requiredParts = requiredParts;
        HasShieldPart = hasShieldPart;
        Skills = skills;
        ShieldSkills = shieldSkills;
    }

    /// <summary>A skill of a set and its level.</summary>
    public sealed record SetSkill(int Id, int Level);

    /// <summary>The id of the set in the datapack.</summary>
    public int Id { get; }

    /// <summary>Whether the set names a shield among its parts.</summary>
    public bool HasShieldPart { get; }

    /// <summary>The skills a complete set gives to the character that wears it.</summary>
    public IReadOnlyList<SetSkill> Skills { get; }

    /// <summary>The skills a complete set gives while its shield is worn: the set has a shield part, and the set is complete.</summary>
    public IReadOnlyList<SetSkill> ShieldSkills { get; }

    /// <summary>Reads a set of the datapack. A piece or a skill element without its id is malformed, and the loader of the datapack refuses it.</summary>
    public static ArmorSetRules From(ArmorSet set)
    {
        var source = set.Source;
        var parts = new List<int[]>();
        foreach (var part in BodyParts)
        {
            var ids = source.Elements(part).Select(element => element.IntAttribute("id")).ToArray();
            if (ids.Length > 0)
            {
                parts.Add(ids);
            }
        }

        var shield = source.Elements("shield").Select(element => element.IntAttribute("id")).ToArray();
        if (shield.Length > 0)
        {
            parts.Add(shield);
        }

        return new ArmorSetRules(
            set.Id,
            parts,
            shield.Length > 0,
            source.Elements("skill").Select(ReadSkill).ToList(),
            source.Elements("shield_skill").Select(ReadSkill).ToList());
    }

    /// <summary>
    /// Whether the set is complete with the given worn items: each part the set names has one of its items worn. A set that names no part is never complete.
    /// </summary>
    public bool IsComplete(IReadOnlyCollection<ItemTemplate> worn)
    {
        if (_requiredParts.Count == 0)
        {
            return false;
        }

        return _requiredParts.All(part => worn.Any(template => part.Contains(template.Id)));
    }

    private static SetSkill ReadSkill(XElement element) => new(element.IntAttribute("id"), element.IntAttribute("level"));
}
