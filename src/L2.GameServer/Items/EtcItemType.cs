#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/type/EtcItemType.java (the classes of the other items: the scrolls, the arrows and bolts, the shots and the rest) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

namespace L2.GameServer.Items;

/// <summary>
/// The class of an item that is neither a weapon nor an armour, from the datapack's <c>etcitem_type</c>. The reference's enumeration has 33 members; the port
/// keeps all of them, so every value of the datapack has a class. The arrows and the bolts are the ammunition of a bow and a crossbow.
/// </summary>
public enum EtcItemType
{
    None,
    Arrow,
    Potion,
    ScrlEnchantWp,
    ScrlEnchantAm,
    Scroll,
    Recipe,
    Material,
    PetCollar,
    CastleGuard,
    Lotto,
    RaceTicket,
    Dye,
    Seed,
    Crop,
    MatureCrop,
    Harvest,
    Seed2,
    TicketOfLord,
    Lure,
    BlessScrlEnchantWp,
    BlessScrlEnchantAm,
    Coupon,
    Elixir,
    ScrlEnchantAttr,
    Bolt,
    ScrlIncEnchantPropWp,
    ScrlIncEnchantPropAm,
    AncientCrystalEnchantWp,
    AncientCrystalEnchantAm,
    RuneSelect,
    Rune,
    Shot,
}

/// <summary>Reads the datapack's <c>etcitem_type</c> values, which are the reference's names.</summary>
public static class EtcItemTypes
{
    /// <summary>The class the datapack names, or <see cref="EtcItemType.None"/> for a name the port does not know.</summary>
    public static EtcItemType Parse(string? etcItemType) => etcItemType?.ToUpperInvariant() switch
    {
        "ARROW" => EtcItemType.Arrow,
        "POTION" => EtcItemType.Potion,
        "SCRL_ENCHANT_WP" => EtcItemType.ScrlEnchantWp,
        "SCRL_ENCHANT_AM" => EtcItemType.ScrlEnchantAm,
        "SCROLL" => EtcItemType.Scroll,
        "RECIPE" => EtcItemType.Recipe,
        "MATERIAL" => EtcItemType.Material,
        "PET_COLLAR" => EtcItemType.PetCollar,
        "CASTLE_GUARD" => EtcItemType.CastleGuard,
        "LOTTO" => EtcItemType.Lotto,
        "RACE_TICKET" => EtcItemType.RaceTicket,
        "DYE" => EtcItemType.Dye,
        "SEED" => EtcItemType.Seed,
        "CROP" => EtcItemType.Crop,
        "MATURECROP" => EtcItemType.MatureCrop,
        "HARVEST" => EtcItemType.Harvest,
        "SEED2" => EtcItemType.Seed2,
        "TICKET_OF_LORD" => EtcItemType.TicketOfLord,
        "LURE" => EtcItemType.Lure,
        "BLESS_SCRL_ENCHANT_WP" => EtcItemType.BlessScrlEnchantWp,
        "BLESS_SCRL_ENCHANT_AM" => EtcItemType.BlessScrlEnchantAm,
        "COUPON" => EtcItemType.Coupon,
        "ELIXIR" => EtcItemType.Elixir,
        "SCRL_ENCHANT_ATTR" => EtcItemType.ScrlEnchantAttr,
        "BOLT" => EtcItemType.Bolt,
        "SCRL_INC_ENCHANT_PROP_WP" => EtcItemType.ScrlIncEnchantPropWp,
        "SCRL_INC_ENCHANT_PROP_AM" => EtcItemType.ScrlIncEnchantPropAm,
        "ANCIENT_CRYSTAL_ENCHANT_WP" => EtcItemType.AncientCrystalEnchantWp,
        "ANCIENT_CRYSTAL_ENCHANT_AM" => EtcItemType.AncientCrystalEnchantAm,
        "RUNE_SELECT" => EtcItemType.RuneSelect,
        "RUNE" => EtcItemType.Rune,
        "SHOT" => EtcItemType.Shot,
        _ => EtcItemType.None,
    };
}
