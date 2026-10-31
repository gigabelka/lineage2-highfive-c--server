#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/ItemTemplate.java (the second type of the item list, TYPE2_*) and entity/item/instance/Item.java (the rules that assign it per class) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Items;

/// <summary>The three item classes of the datapack's <c>type</c> attribute: weapons, armour and everything else.</summary>
public enum ItemKind
{
    Weapon,
    Armor,
    EtcItem,
}

/// <summary>
/// The fields of an item that the port reads so far: its id, name, class and body part. The full template (stats, grade, weight, skills) comes with
/// the registry of M4b; until then the item layer needs only these.
/// </summary>
public sealed record ItemTemplate(int Id, string Name, ItemKind Kind, BodyPart BodyPart)
{
    /// <summary>The second type the item list writes: weapon.</summary>
    public const int Type2Weapon = 0;

    /// <summary>The second type the item list writes: shield or armour.</summary>
    public const int Type2ShieldArmor = 1;

    /// <summary>The second type the item list writes: a ring, an earring, a necklace or a bracelet.</summary>
    public const int Type2Accessory = 2;

    /// <summary>The second type the item list writes: money, Adena and Ancient Adena.</summary>
    public const int Type2Money = 4;

    /// <summary>The second type the item list writes: everything else.</summary>
    public const int Type2Other = 5;

    private const int AdenaId = 57;
    private const int AncientAdenaId = 5575;

    /// <summary>Whether a character can wear the item. Only weapons and armour have a body part the character can wear.</summary>
    public bool IsEquipable => BodyPart != BodyPart.None && Kind != ItemKind.EtcItem;

    /// <summary>
    /// The second type of the item, as the reference assigns it: weapons, shields and armour, accessories, money and the rest. Quest items are not told
    /// apart yet, because the quest flag is read with the quest data; they show as other items.
    /// </summary>
    public int Type2 => Kind switch
    {
        ItemKind.Weapon => Type2Weapon,
        ItemKind.Armor => IsAccessory ? Type2Accessory : Type2ShieldArmor,
        _ => Id is AdenaId or AncientAdenaId ? Type2Money : Type2Other,
    };

    /// <summary>Whether the item is an accessory: a ring, an earring, a necklace or a bracelet. The reference classes it so from its body part.</summary>
    public bool IsAccessory => BodyPart is BodyPart.Neck or BodyPart.LEar or BodyPart.REar or BodyPart.LREar or BodyPart.LFinger
        or BodyPart.RFinger or BodyPart.LRFinger or BodyPart.RBracelet or BodyPart.LBracelet;
}
