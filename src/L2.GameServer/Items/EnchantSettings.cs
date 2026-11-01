#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/PlayerConfig.java (the enchant blacklist and the over-enchant switch) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Config;

namespace L2.GameServer.Items;

/// <summary>
/// The enchant settings of <c>Player.ini</c>: the items that may not be enchanted whatever their template says, whether an item may be enchanted above its
/// scroll's maximum, and the chance with which each kind of elemental stone bestows its attribute. The over-enchant protection's punishment is not ported,
/// because the port has no jail and no item scan.
/// </summary>
public sealed record EnchantSettings(
    bool DisableOverEnchanting,
    IReadOnlySet<int> EnchantBlackList,
    double ElementStoneChance = 50,
    double ElementCrystalChance = 30,
    double ElementJewelChance = 20,
    double ElementEnergyChance = 10)
{
    /// <summary>The shipped values, for a caller with no configuration: the reference's default blacklist, over-enchanting disabled, and its chances.</summary>
    public static EnchantSettings Shipped { get; } = new(true, new HashSet<int>
    {
        7816, 7817, 7818, 7819, 7820, 7821, 7822, 7823, 7824, 7825, 7826, 7827, 7828, 7829, 7830, 7831, 13293, 13294, 13296,
    });

    /// <summary>Reads the settings of the player configuration.</summary>
    public static EnchantSettings From(IniConfigReader player) => new(
        player.GetBool("DisableOverEnchanting", true),
        player.GetIntArray("EnchantBlackList", ",", []).ToHashSet(),
        player.GetDouble("EnchantChanceElementStone", 50),
        player.GetDouble("EnchantChanceElementCrystal", 30),
        player.GetDouble("EnchantChanceElementJewel", 20),
        player.GetDouble("EnchantChanceElementEnergy", 10));

    /// <summary>Whether the item may be enchanted: its template allows it and the blacklist does not name it.</summary>
    public bool IsEnchantable(ItemInstance item) => item.Template.EnchantEnabled && !EnchantBlackList.Contains(item.ItemId);

    /// <summary>The chance, in per cent, that a stone of the kind bestows its attribute.</summary>
    public double ElementChance(ElementalItemType type) => type switch
    {
        ElementalItemType.Stone or ElementalItemType.RoughOre => ElementStoneChance,
        ElementalItemType.Crystal => ElementCrystalChance,
        ElementalItemType.Jewel => ElementJewelChance,
        ElementalItemType.Energy => ElementEnergyChance,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null),
    };
}
