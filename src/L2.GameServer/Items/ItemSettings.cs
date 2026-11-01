#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/RatesConfig.java (RATE_EXTRACTABLE, the multiplier of the items an extractable item or a
// restoration gives) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Config;

namespace L2.GameServer.Items;

/// <summary>
/// The item settings: the multiplier of the items an extractable item or a restoration gives, from <c>Rates.ini</c>, and the price of a freight place and
/// the number of places a freight has, from <c>Player.ini</c>.
/// </summary>
public sealed record ItemSettings(double RateExtractable, int FreightPrice = 1000, int FreightSlots = 200)
{
    /// <summary>The settings the shipped configuration gives.</summary>
    public static ItemSettings Shipped { get; } = new(RateExtractable: 1);

    /// <summary>Reads the settings. The defaults are the reference's.</summary>
    public static ItemSettings From(IniConfigReader rates, IniConfigReader? player = null) => new(
        rates.GetDouble("RateExtractable", 1),
        player?.GetInt("FreightPrice", 1000) ?? 1000,
        player?.GetInt("MaximumFreightSlots", 200) ?? 200);
}
