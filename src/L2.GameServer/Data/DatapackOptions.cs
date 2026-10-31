#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/GeneralConfig.java (the CustomItemsLoad, CustomNpcData and CustomSkillsLoad switches that decide whether the custom datapack files are read) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Config;

namespace L2.GameServer.Data;

/// <summary>
/// The switches of <c>General.ini</c> that decide which custom datapack files the loaders read. A custom file replaces the base definition with the same
/// key, so a switch that is off leaves the base definitions in place.
/// </summary>
/// <param name="CustomItems">Read <c>stats/items/custom</c> (<c>CustomItemsLoad</c>).</param>
/// <param name="CustomNpcs">Read <c>stats/npcs/custom</c> (<c>CustomNpcData</c>).</param>
/// <param name="CustomSkills">Read <c>stats/skills/custom</c> (<c>CustomSkillsLoad</c>).</param>
public sealed record DatapackOptions(bool CustomItems, bool CustomNpcs, bool CustomSkills)
{
    /// <summary>The values that <c>config/General.ini</c> ships with, which the tests and a start without that file use.</summary>
    public static DatapackOptions Shipped { get; } = new(CustomItems: true, CustomNpcs: true, CustomSkills: true);

    /// <summary>Reads the three switches. An absent key is off, as the reference's GeneralConfig reads it.</summary>
    public static DatapackOptions From(IniConfigReader general) => new(
        CustomItems: general.GetBool("CustomItemsLoad", false),
        CustomNpcs: general.GetBool("CustomNpcData", false),
        CustomSkills: general.GetBool("CustomSkillsLoad", false));
}
