#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/items/ExtractableItems.java (the use of a pack that gives the items of its capsuled_items
// list) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Items.Handlers;

/// <summary>
/// An extractable item: it is spent and gives the items of its <c>capsuled_items</c>, each rolled by its own chance. The count of a product is multiplied by
/// <c>RateExtractable</c>. A non-stackable product gives one item for each count, as the reference adds it.
/// </summary>
/// <remarks>
/// Two differences from the reference, both recorded in <c>docs/items-enchant-henna.md</c>: the chance is read as a percentage, as the data writes it and as
/// the reference's <c>RestorationRandom</c> reads its chances, where the reference's extractable handler rolls it over 100000; and the reference's loop that
/// repeats until the minimum number of products is extracted is cut off after a pass that adds nothing, because the reference's loop never ends when no
/// product's chance passes.
/// </remarks>
public sealed class ExtractableItems(ILogger<ExtractableItems> logger) : IItemHandler
{
    /// <summary>The line the reference sends when the pack gives nothing.</summary>
    public const string NothingFoundMessage = "There was nothing found inside.";

    /// <summary>The line the reference sends when the inventory is too full to take the products.</summary>
    public const string TooFullMessage = "You've exceeded the limit and cannot retrieve the item. Please check your limit in the inventory.";

    /// <summary>The share of the inventory the reference lets the products take, in per cent.</summary>
    private const int CapacityPercent = 80;

    public IReadOnlyList<string> Keys => ["ExtractableItems"];

    public bool OnItemUse(Player player, ItemInstance item, bool forceUse)
    {
        var products = item.Template.Products;
        var templates = player.Registry.Items;
        if (products.Count == 0 || templates is null)
        {
            return false;
        }

        if (player.NonQuestItemCount > player.InventoryLimit * CapacityPercent / 100)
        {
            player.Notifier?.SendMessage(TooFullMessage);
            return false;
        }

        player.Inventory.DestroyItem(item, 1);

        var rate = player.Registry.ItemSettings.RateExtractable;
        var extracted = new Dictionary<int, long>();
        var minimum = item.Template.ExtractableCountMin;
        var maximum = item.Template.ExtractableCountMax;
        var passes = 0;
        do
        {
            var added = ExtractPass(player, products, templates, rate, maximum, extracted);
            if (extracted.Count >= minimum || !added)
            {
                break;
            }
        }
        while (++passes < 100);

        if (extracted.Count == 0)
        {
            player.Notifier?.SendMessage(NothingFoundMessage);
        }

        player.Notifier?.SendItems();
        return true;
    }

    /// <summary>
    /// One pass over the products: each product is rolled, and the ones that pass are given, until the maximum number of products is reached. Returns
    /// whether anything was given.
    /// </summary>
    private bool ExtractPass(
        Player player,
        IReadOnlyList<ExtractableProduct> products,
        ItemTemplates templates,
        double rate,
        int maximum,
        Dictionary<int, long> extracted)
    {
        var added = false;
        foreach (var product in products)
        {
            if (maximum > 0 && extracted.Count >= maximum)
            {
                break;
            }

            if (Random.Shared.NextDouble() * 100 >= product.Chance)
            {
                continue;
            }

            var low = (long)(product.MinCount * rate);
            var high = (long)(product.MaxCount * rate);
            var count = high == low ? low : Random.Shared.NextInt64(low, high + 1);
            if (count <= 0)
            {
                continue;
            }

            if (templates.Find(product.Id) is not { } template)
            {
                logger.LogWarning("An extractable item names the product {ProductId}, which the datapack does not define.", product.Id);
                continue;
            }

            var enchant = product.MaxEnchant > 0 ? Random.Shared.Next(product.MinEnchant, product.MaxEnchant + 1) : 0;
            if (template.Stackable || count == 1)
            {
                var stack = player.Inventory.AddItem(template, count);
                if (enchant > 0)
                {
                    stack.EnchantLevel = enchant;
                }
            }
            else
            {
                for (var remaining = count; remaining > 0; remaining--)
                {
                    var single = player.Inventory.AddItem(template, 1);
                    if (enchant > 0)
                    {
                        single.EnchantLevel = enchant;
                    }
                }
            }

            extracted[product.Id] = extracted.GetValueOrDefault(product.Id) + count;
            added = true;
        }

        return added;
    }
}
