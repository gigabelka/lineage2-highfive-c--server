#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/ItemTemplate.java (the second type of the item list, TYPE2_*; the weight, the grade, the stackable flag and the shot and ammunition classes) and entity/item/instance/Item.java (the rules that assign it per class) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;

namespace L2.GameServer.Items;

/// <summary>The three item classes of the datapack's <c>type</c> attribute: weapons, armour and everything else.</summary>
public enum ItemKind
{
    Weapon,
    Armor,
    EtcItem,
}

/// <summary>One skill an item gives when it is used: its id and its level, as <c>&lt;skill id="2031" level="1"/&gt;</c> names it.</summary>
public readonly record struct ItemSkillRef(int Id, int Level);

/// <summary>
/// An item of the datapack: its id, name, class, body part and the attributes the item layer reads. The stat functions of the item are kept as the datapack
/// gives them; the item applies them while it is worn, the enchant functions through <c>EnchantFuncs</c>. The ones with a condition are not applied.
/// </summary>
public sealed record ItemTemplate(
    int Id,
    string Name,
    ItemKind Kind,
    BodyPart BodyPart,
    int Weight = 0,
    ItemGrade Grade = ItemGrade.None,
    bool Stackable = false,
    bool EnchantEnabled = false,
    WeaponType WeaponType = WeaponType.None,
    ArmorType ArmorType = ArmorType.None,
    EtcItemType EtcType = EtcItemType.None,
    string Handler = "",
    int SoulShots = 0,
    int SpiritShots = 0,
    IReadOnlyList<FuncTemplate>? Funcs = null,
    bool IsMagicWeapon = false,
    string Enchant4Skill = "",
    ItemActionType DefaultAction = ItemActionType.None,
    bool ImmediateEffect = false,
    bool ExImmediateEffect = false,
    bool QuestItem = false,
    bool Tradable = true,
    bool Depositable = true,
    IReadOnlyList<ItemSkillRef>? ItemSkills = null,
    IReadOnlyList<ExtractableProduct>? ExtractableItems = null,
    IReadOnlyList<ConditionBlock>? Conditions = null,
    int ExtractableCountMin = 0,
    int ExtractableCountMax = 0,
    bool ElementEnabled = false,
    IReadOnlyList<Elemental>? BaseElements = null,
    // The grade as the datapack writes it, such as S80. The release of an elemental attribute prices S, S80 and S84 apart, which Grade folds
    // together for the expertise penalty.
    string CrystalType = "",

    // Whether another character of the account may receive the item as a freight package, as is_freightable says.
    bool Freightable = false,

    // The reuse delay of a used item, in milliseconds, as reuse_delay gives it; zero for an item that may be used again at once.
    int ReuseDelayMs = 0,

    // The shared reuse group of the item, as shared_reuse_group gives it; zero for an item of no group. Items of one group are disabled together.
    int SharedReuseGroup = 0)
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

    /// <summary>The item id of Adena, the money the client shows and the hennas and other services cost.</summary>
    public const int AdenaId = 57;

    private const int AncientAdenaId = 5575;

    /// <summary>
    /// The item id the client draws, as the reference's <c>getDisplayId</c> reads the template's <c>displayId</c> and falls back to the item id. The
    /// trimmed datapack sets no <c>displayId</c>, so the two are the same for every item of the port.
    /// </summary>
    public int DisplayId => Id;

    /// <summary>The stat functions of the item, which the item applies while it is worn. Empty for an item with none.</summary>
    public IReadOnlyList<FuncTemplate> StatFuncs => Funcs ?? [];

    /// <summary>The skills the item gives when it is used. Empty for an item with none.</summary>
    public IReadOnlyList<ItemSkillRef> Skills => ItemSkills ?? [];

    /// <summary>The items an extractable item or a capsule gives, with their chances. Empty for an item with none.</summary>
    public IReadOnlyList<ExtractableProduct> Products => ExtractableItems ?? [];

    /// <summary>The conditions of the item, which the client's use checks. Empty for an item with none.</summary>
    public IReadOnlyList<ConditionBlock> UseConditions => Conditions ?? [];

    /// <summary>
    /// The elemental attributes the datapack gives the item itself, as the reference records the <c>firePower</c>, <c>fireRes</c> and like functions of an
    /// item's <c>stats</c> block. They are read for the client's item entry; the statistics they carry are applied as the item's ordinary functions. Empty
    /// for an item with none.
    /// </summary>
    public IReadOnlyList<Elemental> BaseElementals => BaseElements ?? [];

    /// <summary>Whether a stone may be applied to the item, as the item's <c>element_enabled</c> says.</summary>
    public bool IsElementable => ElementEnabled;

    /// <summary>Whether the item is a potion, which may be used during a cast and is consumed by its skill.</summary>
    public bool IsPotion => EtcType == EtcItemType.Potion;

    /// <summary>Whether the item is an elixir, which may be used during a cast and is consumed by its skill.</summary>
    public bool IsElixir => EtcType == EtcItemType.Elixir;

    /// <summary>Whether the item is a scroll, which may be used during a cast and is consumed by its skill.</summary>
    public bool IsScroll => EtcType == EtcItemType.Scroll;

    /// <summary>Whether a character can wear the item. Only weapons and armour have a body part the character can wear.</summary>
    public bool IsEquipable => BodyPart != BodyPart.None && Kind != ItemKind.EtcItem;

    /// <summary>
    /// Whether the item may be deposited in a warehouse or sent as a freight, as <c>is_depositable</c> says; and whether it may be traded, which a freight
    /// also needs, as <c>is_tradable</c> says. A worn item is never deposited, which the containers check.
    /// </summary>
    public bool CanBeDeposited(bool privateWarehouse) => Depositable && (privateWarehouse || Tradable);

    /// <summary>Whether another character of the account may receive the item as a freight package, as <c>is_freightable</c> says.</summary>
    public bool IsFreightable => Freightable;

    /// <summary>Whether the item is a weapon that shoots: a bow or a crossbow.</summary>
    public bool IsRangedWeapon => Kind == ItemKind.Weapon && WeaponType.IsRanged();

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

    /// <summary>
    /// The skill an armour or a weapon gives while it is equipped at an enchant level of 4 or more, as <c>enchant4_skill</c> names it, or null when it
    /// gives none. The value is the datapack's <c>id-level</c> reference.
    /// </summary>
    public (int Id, int Level)? Enchant4SkillRef
    {
        get
        {
            var parts = Enchant4Skill.Split('-', 2);
            return parts.Length == 2 && int.TryParse(parts[0], out var id) && int.TryParse(parts[1], out var level) ? (id, level) : null;
        }
    }
}
