#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/instance/Item.java (an item of a character: its object id, its count, its place, its paperdoll slot and its elemental attributes) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Stats;

namespace L2.GameServer.Items;

/// <summary>
/// An item a character owns, with its template resolved. The count, the place and the slot change as the character plays, so the instance is mutable; its
/// identity is its object id. <see cref="Slot"/> is the paperdoll slot when the item is worn, and its place in the inventory when it is not.
/// </summary>
public sealed class ItemInstance(int objectId, ItemTemplate template, long count, int enchantLevel, ItemLocation location, int slot)
{
    /// <summary>The attack element the reference gives an item with none, which the client's item entry carries.</summary>
    public const int NoElement = -2;

    private readonly List<Elemental> _elementals = [];

    /// <summary>The object id of the item, unique on the server.</summary>
    public int ObjectId { get; } = objectId;

    /// <summary>The template of the item: its id, its class and its attributes.</summary>
    public ItemTemplate Template { get; } = template;

    /// <summary>The template id of the item, which is what the trainer and the datapack name.</summary>
    public int ItemId => Template.Id;

    /// <summary>The number of items in the stack. A stack that reaches zero leaves the inventory.</summary>
    public long Count { get; set; } = count;

    /// <summary>
    /// The enchant level. The enchant process comes with M9b; until then the level is as the store gave it, and an administrator may set it with
    /// <c>//enchant</c>.
    /// </summary>
    public int EnchantLevel { get; set; } = enchantLevel;

    /// <summary>Where the item is: the inventory, or worn on the paperdoll.</summary>
    public ItemLocation Location { get; set; } = location;

    /// <summary>The paperdoll slot when the item is worn, or its place in the inventory when it is not.</summary>
    public int Slot { get; set; } = slot;

    /// <summary>Whether the item is worn. A worn item is in the paperdoll slot <see cref="Slot"/>.</summary>
    public bool IsEquipped => Location == ItemLocation.Paperdoll;

    /// <summary>Whether the item is a weapon.</summary>
    public bool IsWeapon => Template.Kind == ItemKind.Weapon;

    /// <summary>Whether the item is an armour.</summary>
    public bool IsArmor => Template.Kind == ItemKind.Armor;

    /// <summary>The elemental attributes the item has been given, in the order they were bestowed. Empty for an item with none.</summary>
    public IReadOnlyList<Elemental> Elementals => _elementals;

    /// <summary>
    /// Whether a stone may be applied to the item: its template allows it and it is carried or worn. Every item the port holds is in one of those places, so
    /// the template's flag is the whole check.
    /// </summary>
    public bool IsElementable => Template.IsElementable && Location is ItemLocation.Inventory or ItemLocation.Paperdoll;

    /// <summary>The attribute of an element, or null when the item has none of that element.</summary>
    public Elemental? GetElemental(int element) => _elementals.Find(attribute => attribute.Element == element);

    /// <summary>
    /// The attack element of the item, as the reference's <c>getAttackElementType</c> reads it: the template's first elemental when it has one, otherwise the
    /// item's first, and <see cref="NoElement"/> for anything that is not a weapon or has no attribute.
    /// </summary>
    public int AttackElementType
    {
        get
        {
            if (!IsWeapon)
            {
                return NoElement;
            }

            if (Template.BaseElementals.Count > 0)
            {
                return Template.BaseElementals[0].Element;
            }

            return _elementals.Count > 0 ? _elementals[0].Element : NoElement;
        }
    }

    /// <summary>The power of the attack element, as the reference's <c>getAttackElementPower</c> reads it, or zero when there is none.</summary>
    public int AttackElementPower
    {
        get
        {
            if (!IsWeapon)
            {
                return 0;
            }

            if (Template.BaseElementals.Count > 0)
            {
                return Template.BaseElementals[0].Value;
            }

            return _elementals.Count > 0 ? _elementals[0].Value : 0;
        }
    }

    /// <summary>
    /// The item's resistance to an element, as the reference's <c>getElementDefAttr</c> reads it: only an armour has one, and a template with any elemental
    /// attribute of its own gives the value instead of the item's.
    /// </summary>
    public int ElementDefenceValue(int element)
    {
        if (!IsArmor)
        {
            return 0;
        }

        if (Template.BaseElementals.Count > 0)
        {
            return Template.BaseElementals.FirstOrDefault(attribute => attribute.Element == element)?.Value ?? 0;
        }

        return GetElemental(element)?.Value ?? 0;
    }

    /// <summary>Gives the item an attribute, replacing the value of the same element or appending a new one.</summary>
    public void SetElement(int element, int value)
    {
        if (GetElemental(element) is { } existing)
        {
            existing.Value = value;
        }
        else
        {
            _elementals.Add(new Elemental(element, value));
        }
    }

    /// <summary>
    /// Takes an attribute off the item, or every attribute when the element is <see cref="Elements.None"/>, as the reference's <c>clearElementAttr</c> does.
    /// </summary>
    /// <returns>Whether an attribute was removed.</returns>
    public bool ClearElement(int element)
    {
        if (element == Elements.None)
        {
            if (_elementals.Count == 0)
            {
                return false;
            }

            _elementals.Clear();
            return true;
        }

        return _elementals.RemoveAll(attribute => attribute.Element == element) > 0;
    }

    /// <summary>Puts the item's attributes on a character that just put it on: a power for a weapon and a resistance for an armour.</summary>
    public void ApplyElementBonus(Player player)
    {
        foreach (var attribute in _elementals)
        {
            attribute.ApplyBonus(player, IsArmor);
        }
    }

    /// <summary>Takes the item's attributes off a character that took it off.</summary>
    public void RemoveElementBonus(Player player)
    {
        foreach (var attribute in _elementals)
        {
            attribute.RemoveBonus(player);
        }
    }

    /// <summary>Reapplies the item's attributes with their values, after the attribute enchant changed one while the item is worn.</summary>
    public void UpdateElementBonus(Player player)
    {
        foreach (var attribute in _elementals)
        {
            attribute.UpdateBonus(player, IsArmor);
        }
    }

    public override string ToString() => $"{Template.Name} ({ObjectId}) x{Count}";
}
