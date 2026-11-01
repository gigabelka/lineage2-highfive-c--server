#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/effects/{Restoration,RestorationRandom}.java (the instant effects that give a character
// the items a capsule or an extractable item holds) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Skills;

namespace L2.GameServer.Effects;

/// <summary>
/// The <c>Restoration</c> effect: it gives the character one item, as a capsule's skill does. The count is not multiplied by <c>RateExtractable</c>, as the
/// reference does not multiply it either. An item template the datapack does not define gives nothing.
/// </summary>
public sealed class Restoration(EffectTemplate template) : Effect(template)
{
    private readonly int _itemId = template.Parameters.GetInt("itemId", 0);
    private readonly long _itemCount = ItemGrant.CountParameter(template);
    private readonly int _enchantLevel = template.Parameters.GetInt("itemEnchantmentLevel", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected is not Player player || _itemId <= 0 || _itemCount <= 0)
        {
            return;
        }

        if (ItemGrant.Grant(player, _itemId, _itemCount, _enchantLevel))
        {
            player.Notifier?.SendItems();
        }
    }
}

/// <summary>
/// The <c>RestorationRandom</c> effect: it rolls the groups the datapack writes, and gives the items of the one the roll falls in, each counted by
/// <c>RateExtractable</c> and enchanted in the range the item names. The roll is the reference's: a chance out of 100 over the groups in their order.
/// </summary>
public sealed class RestorationRandom(EffectTemplate template) : Effect(template)
{
    /// <summary>The line the reference sends when the roll gives nothing.</summary>
    public const string NothingFoundMessage = "There was nothing found inside.";

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected is not Player player || Template.RestorationItems is not { } groups)
        {
            return;
        }

        var roll = 100 * Random.Shared.NextDouble();
        double from = 0;
        IReadOnlyList<RestorationItem>? chosen = null;
        foreach (var group in groups)
        {
            if (roll >= from && roll <= from + group.Chance)
            {
                chosen = group.Items;
                break;
            }

            from += group.Chance;
        }

        if (chosen is null || chosen.Count == 0)
        {
            player.Notifier?.SendMessage(NothingFoundMessage);
            return;
        }

        var rate = player.Registry.ItemSettings.RateExtractable;
        var granted = false;
        foreach (var item in chosen)
        {
            if (item.Id <= 0 || item.Count <= 0)
            {
                continue;
            }

            var count = (long)(item.Count * rate);
            if (count <= 0)
            {
                continue;
            }

            var enchant = item.MaxEnchant > 0 ? Random.Shared.Next(item.MinEnchant, item.MaxEnchant + 1) : 0;
            granted |= ItemGrant.Grant(player, item.Id, count, enchant);
        }

        if (granted)
        {
            player.Notifier?.SendItems();
        }
        else
        {
            player.Notifier?.SendMessage(NothingFoundMessage);
        }
    }
}

/// <summary>The item grant the two restoration effects share: the template's lookup, the split of a non-stackable count, and the enchant level.</summary>
internal static class ItemGrant
{
    /// <summary>The <c>itemCount</c> parameter of an effect, as a long. The datapack writes it as a plain number.</summary>
    public static long CountParameter(EffectTemplate template) =>
        template.Parameters.Contains("itemCount")
            ? long.Parse(template.Parameters.GetString("itemCount"), System.Globalization.CultureInfo.InvariantCulture)
            : 0;

    /// <summary>
    /// Gives a count of an item to a character. A stackable item joins its stack; a non-stackable one gives one item for each count, as the reference's
    /// <c>addItem</c> does. Returns whether the datapack defines the item.
    /// </summary>
    public static bool Grant(Player player, int itemId, long count, int enchantLevel)
    {
        if (player.Registry.Items?.Find(itemId) is not { } template)
        {
            return false;
        }

        if (template.Stackable || count == 1)
        {
            var item = player.Inventory.AddItem(template, count);
            if (enchantLevel > 0)
            {
                item.EnchantLevel = enchantLevel;
            }

            return true;
        }

        for (var remaining = count; remaining > 0; remaining--)
        {
            var item = player.Inventory.AddItem(template, 1);
            if (enchantLevel > 0)
            {
                item.EnchantLevel = enchantLevel;
            }
        }

        return true;
    }
}
