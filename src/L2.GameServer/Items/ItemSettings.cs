#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/RatesConfig.java (RATE_EXTRACTABLE and DISABLE_MONSTER_DROPS),
// config/PlayerConfig.java (AUTO_LOOT, AUTO_LOOT_RAIDS and AUTO_LOOT_HERBS) and config/GeneralConfig.java (AUTODESTROY_ITEM_AFTER and MULTIPLE_ITEM_DROP)
// (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Config;

namespace L2.GameServer.Items;

/// <summary>
/// The item settings: the multiplier of the items an extractable item or a restoration gives, from <c>Rates.ini</c>; the price of a freight place and
/// the number of places a freight has, the automatic looting and the herb looting, from <c>Player.ini</c>; and the time an item dropped on the ground
/// stays, from <c>General.ini</c>. <see cref="DisableMonsterDrops"/> is the shipped <c>Rates.ini</c>'s key that turns every monster's death drop off.
/// </summary>
public sealed record ItemSettings(
    double RateExtractable,
    int FreightPrice = 1000,
    int FreightSlots = 200,
    bool DisableMonsterDrops = false,
    bool AutoLoot = false,
    bool AutoLootRaids = false,
    bool AutoLootHerbs = false,
    int AutoDestroyItemAfterSeconds = 600,
    bool MultipleItemDrop = true)
{
    /// <summary>The settings the shipped configuration gives when a world is built without a configuration file.</summary>
    public static ItemSettings Shipped { get; } = new(RateExtractable: 1);

    /// <summary>Reads the settings. The defaults are the reference's.</summary>
    /// <param name="rates"><c>Rates.ini</c>.</param>
    /// <param name="player"><c>Player.ini</c>.</param>
    /// <param name="general"><c>General.ini</c>.</param>
    public static ItemSettings From(IniConfigReader rates, IniConfigReader? player = null, IniConfigReader? general = null) => new(
        rates.GetDouble("RateExtractable", 1),
        player?.GetInt("FreightPrice", 1000) ?? 1000,
        player?.GetInt("MaximumFreightSlots", 200) ?? 200,
        rates.GetBool("DisableMonsterDrops", false),
        player?.GetBool("AutoLoot", false) ?? false,
        player?.GetBool("AutoLootRaids", false) ?? false,
        player?.GetBool("AutoLootHerbs", false) ?? false,
        general?.GetInt("AutoDestroyDroppedItemAfter", 600) ?? 600,
        general?.GetBool("MultipleItemDrop", true) ?? true);
}
