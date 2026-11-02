#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/serverpackets/{UserInfo,ItemList,AbstractItemPacket,InventoryUpdate,ChooseInventoryItem,
// EnchantResult,ExPutEnchantTargetItemResult,ExPutEnchantSupportItemResult}.java (the item list and the packets of the client's enchant) (MIT,
// Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Stats;
using L2.GameServer.World;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// The character's own info, sent when it enters the world. The attack, defence and speed values that depend on the stats come with M5; until
/// then they are zero, except the speeds, which are the template's base values, and the multipliers, which are one. The weight is not counted yet
/// (M9a), so the load is zero. The inventory limit is the shipped value of <c>MaximumSlotsForNoDwarf</c> and <c>MaximumSlotsForDwarf</c>.
/// </summary>
internal sealed class UserInfoPacket(Player player, ExperienceTable experience) : WritablePacket<GameClient>
{
    /// <summary>The name colour the reference gives every character by default.</summary>
    private const int DefaultNameColor = 0xFFFFFF;

    /// <summary>The title colour the reference gives every character by default.</summary>
    private const int DefaultTitleColor = 0xECF9A2;

    private const int InventoryLimitNoDwarf = 80;
    private const int InventoryLimitDwarf = 100;

    protected override bool Write(GameClient client, PacketWriter writer)
    {
        var template = player.Template;
        writer.WriteByte(GameServerOpcodes.UserInfo);
        writer.WriteInt32(player.X);
        writer.WriteInt32(player.Y);
        writer.WriteInt32(player.Z);
        writer.WriteInt32(0); // the vehicle the character rides: none in the sandbox
        writer.WriteInt32(player.ObjectId);
        writer.WriteStringZ(player.Name);
        writer.WriteInt32((int)player.Race);
        writer.WriteInt32(player.IsFemale ? 1 : 0);
        writer.WriteInt32(player.BaseClassId);
        writer.WriteInt32(player.Level);
        writer.WriteInt64(player.Exp);
        writer.WriteDouble(experience.ProgressOf(player.Exp, player.Level));
        // The reference sends the character's attributes, not the class template's: the hennas of M9b change them.
        writer.WriteInt32(player.Strength);
        writer.WriteInt32(player.Dexterity);
        writer.WriteInt32(player.Constitution);
        writer.WriteInt32(player.Intelligence);
        writer.WriteInt32(player.Wittiness);
        writer.WriteInt32(player.Mentality);
        writer.WriteInt32(player.MaxHp);
        writer.WriteInt32((int)Math.Round(player.CurrentHp));
        writer.WriteInt32(player.MaxMp);
        writer.WriteInt32((int)Math.Round(player.CurrentMp));
        writer.WriteInt32((int)player.Sp);
        writer.WriteInt32(0); // the current load
        writer.WriteInt32(0); // the maximum load
        writer.WriteInt32(player.Inventory.Weapon is null ? 20 : 40);

        // The paperdoll, three times over: the object ids, the item ids and the augmentations.
        var worn = Paperdoll.ReadOrder.Select(player.Inventory.ItemInSlot).ToList();
        foreach (var item in worn)
        {
            writer.WriteInt32(item?.ObjectId ?? 0);
        }

        foreach (var item in worn)
        {
            writer.WriteInt32(item?.Template.Id ?? 0);
        }

        foreach (var item in worn)
        {
            writer.WriteInt32(0); // the augmentation, which the tables of the trimmed datapack do not give
        }

        writer.WriteInt32(0); // the talisman slots
        writer.WriteInt32(0); // whether a cloak can be worn
        writer.WriteInt32((int)player.PAtk(null));
        writer.WriteInt32((int)player.PAtkSpd);
        writer.WriteInt32((int)player.PDef(null));
        writer.WriteInt32(player.EvasionRate(null));
        writer.WriteInt32(player.Accuracy);
        writer.WriteInt32(player.CriticalHit(null, null));
        writer.WriteInt32((int)player.MAtk(null, null));
        writer.WriteInt32(player.MAtkSpd);
        writer.WriteInt32((int)player.PAtkSpd); // P. Atk. Spd., written a second time, as the reference does
        writer.WriteInt32((int)player.MDef(null, null));
        writer.WriteInt32(0); // the PvP flag
        writer.WriteInt32(player.Karma);
        writer.WriteInt32((int)Math.Round(player.RunSpeed));
        writer.WriteInt32((int)Math.Round(player.WalkSpeed));
        writer.WriteInt32((int)Math.Round(player.SwimRunSpeed));
        writer.WriteInt32((int)Math.Round(player.SwimWalkSpeed));
        writer.WriteInt32(0); // the flying run speed: the character does not fly
        writer.WriteInt32(0); // the flying walk speed
        writer.WriteInt32(0); // the flying run speed, written a second time
        writer.WriteInt32(0); // the flying walk speed, written a second time
        writer.WriteDouble(1.0); // the movement multiplier
        writer.WriteDouble(1.0); // the attack speed multiplier
        writer.WriteDouble(player.CollisionRadius);
        writer.WriteDouble(player.CollisionHeight);
        writer.WriteInt32(player.HairStyle);
        writer.WriteInt32(player.HairColor);
        writer.WriteInt32(player.Face);
        writer.WriteInt32(0); // the builder level: no GM in the sandbox yet
        writer.WriteStringZ(player.Title);
        writer.WriteInt32(player.ClanId);
        writer.WriteInt32(0); // the clan crest
        writer.WriteInt32(0); // the ally id
        writer.WriteInt32(0); // the ally crest
        writer.WriteInt32(0); // the relation to the siege
        writer.WriteByte(0); // the mount type
        writer.WriteByte(0); // the private store type
        writer.WriteByte(0); // whether the character has the dwarven craft
        writer.WriteInt32(player.PkKills);
        writer.WriteInt32(player.PvpKills);
        writer.WriteInt16(0); // the cubics: none
        writer.WriteByte(0); // whether the character is in a party room
        writer.WriteInt32(0); // the abnormal visual effects
        writer.WriteByte(0); // water (1) or flying mounted (2): neither
        writer.WriteInt32(0); // the clan privileges
        writer.WriteInt16(0); // the recommendations left
        writer.WriteInt16(0); // the recommendations received
        writer.WriteInt32(0); // the mount's NPC id
        writer.WriteInt16((short)(player.Race == Race.Dwarf ? InventoryLimitDwarf : InventoryLimitNoDwarf));
        writer.WriteInt32(player.ClassId);
        writer.WriteInt32(0); // the special effects
        writer.WriteInt32(player.MaxCp);
        writer.WriteInt32((int)Math.Round(player.CurrentCp));
        writer.WriteByte(0); // the enchant effect
        writer.WriteByte(0); // the team
        writer.WriteInt32(0); // the large clan crest
        writer.WriteByte(0); // whether the character is a noble
        writer.WriteByte(0); // whether the character is a hero
        writer.WriteByte(0); // whether the character is fishing
        writer.WriteInt32(0); // the fishing point, x
        writer.WriteInt32(0); // the fishing point, y
        writer.WriteInt32(0); // the fishing point, z
        writer.WriteInt32(DefaultNameColor);
        writer.WriteByte(player.IsRunning ? (byte)1 : (byte)0);
        writer.WriteInt32(0); // the pledge class
        writer.WriteInt32(0); // the pledge type
        writer.WriteInt32(DefaultTitleColor);
        writer.WriteInt32(0); // the cursed weapon level
        writer.WriteInt32(0); // the transformation
        writer.WriteInt16((short)player.AttackElement);
        writer.WriteInt16((short)player.AttackElementValue(player.AttackElement));
        for (var element = 0; element < 6; element++)
        {
            writer.WriteInt16((short)player.DefenseElementValue(element));
        }

        writer.WriteInt32(0); // the agathion
        writer.WriteInt32(0); // the fame
        writer.WriteInt32(0); // whether the minimap is allowed
        writer.WriteInt32(player.VitalityPoints);
        writer.WriteInt32(0); // the special abnormal visual effect
        return true;
    }
}

/// <summary>
/// The items the character owns. Each item is written with its object id, its id, its place, its count, its second type, whether it is worn, its
/// body part, its enchant level, its mana and time, its elemental attack and defence and its enchant options. The item list has no inventory block.
/// </summary>
internal sealed class ItemListPacket(IReadOnlyList<ItemInstance> items, bool showWindow) : WritablePacket<GameClient>
{
    /// <summary>The mana of an item that is not a shadow item, and the time of an item that has no time limit, as the reference writes them.</summary>
    private const int NoMana = -1;
    private const int NoTime = -9999;

    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.ItemList);
        writer.WriteInt16((short)(showWindow ? 1 : 0));
        writer.WriteInt16((short)items.Count);
        foreach (var item in items)
        {
            WriteItem(writer, item);
        }

        writer.WriteInt16(0); // the inventory block: none
        return true;
    }

    /// <summary>Writes one item in the layout the item list, the inventory update and the other item packets share.</summary>
    internal static void WriteItem(PacketWriter writer, ItemInstance item)
    {
        writer.WriteInt32(item.ObjectId);
        writer.WriteInt32(item.Template.Id);
        writer.WriteInt32(item.Slot);
        writer.WriteInt64(item.Count);
        writer.WriteInt16((short)item.Template.Type2);
        writer.WriteInt16(0); // the custom type 1
        writer.WriteInt16((short)(item.IsEquipped ? 1 : 0));
        writer.WriteInt32((int)item.Template.BodyPart);
        writer.WriteInt16((short)item.EnchantLevel);
        writer.WriteInt16(0); // the custom type 2
        writer.WriteInt32(0); // the augmentation
        writer.WriteInt32(NoMana);
        writer.WriteInt32(NoTime);
        writer.WriteInt16((short)item.AttackElementType);
        writer.WriteInt16((short)item.AttackElementPower);
        for (var element = 0; element < 6; element++)
        {
            writer.WriteInt16((short)item.ElementDefenceValue(element));
        }

        for (var option = 0; option < 3; option++)
        {
            writer.WriteInt16(0); // the enchant options
        }
    }
}

/// <summary>
/// A warehouse window: the deposit list of what the character may store, or the withdrawal list of what the warehouse holds. Each entry is written in the
/// item list's layout and then its object id again, as the reference's <c>WareHouseDepositList</c> and <c>WareHouseWithdrawalList</c> write it.
/// </summary>
internal sealed class WarehouseListPacket(bool isDeposit, int warehouseType, long adena, IReadOnlyList<ItemInstance> items) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(isDeposit ? GameServerOpcodes.WareHouseDepositList : GameServerOpcodes.WareHouseWithdrawalList);
        writer.WriteInt16((short)warehouseType);
        writer.WriteInt64(adena);
        writer.WriteInt16((short)items.Count);
        foreach (var item in items)
        {
            ItemListPacket.WriteItem(writer, item);
            writer.WriteInt32(item.ObjectId);
        }

        return true;
    }
}

/// <summary>
/// A change to the character's items. The packet carries the number of changes and, for each, the change's kind (one for a new item, two for a modified
/// one and three for a removed one) and the item. The layout of the item is the item list's.
/// </summary>
internal sealed class InventoryUpdatePacket(IReadOnlyList<ItemUpdate> changes) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.InventoryUpdate);
        writer.WriteInt16((short)changes.Count);
        foreach (var change in changes)
        {
            writer.WriteInt16((short)change.Kind);
            ItemListPacket.WriteItem(writer, change.Item);
        }

        return true;
    }
}

/// <summary>The client is asked to choose the item to enchant with the scroll it used. The packet carries the scroll's template id.</summary>
internal sealed class ChooseInventoryItemPacket(int scrollItemId) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.ChooseInventoryItem);
        writer.WriteInt32(scrollItemId);
        return true;
    }
}

/// <summary>
/// The result of an enchant attempt: the code, and the crystals a destroyed item gave. The port gives no crystals, so the last two values are zero; the
/// reference writes the count as a long.
/// </summary>
internal sealed class EnchantResultPacket(EnchantResultCode code) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.EnchantResult);
        writer.WriteInt32((int)code);
        writer.WriteInt32(0); // the crystal item id
        writer.WriteInt64(0); // the number of crystals
        return true;
    }
}

/// <summary>The calculator of the item the character used. The packet carries the item's template id.</summary>
internal sealed class ShowCalculatorPacket(int calculatorId) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.ShowCalculator);
        writer.WriteInt32(calculatorId);
        return true;
    }
}

/// <summary>
/// A dice roll: the roller's object id, the dice item, the number rolled and the point the die lands at. The reference's <c>Dice</c>.
/// </summary>
internal sealed class DicePacket(int objectId, int itemId, int number, int x, int y, int z) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Dice);
        writer.WriteInt32(objectId);
        writer.WriteInt32(itemId);
        writer.WriteInt32(number);
        writer.WriteInt32(x);
        writer.WriteInt32(y);
        writer.WriteInt32(z);
        return true;
    }
}

/// <summary>
/// The time an item stays disabled by its reuse delay or by its shared group, as the reference's <c>ExUseSharedGroupItem</c> writes it. The client greys
/// the icons of the group's items. The packet carries seconds, while the port counts milliseconds.
/// </summary>
internal sealed class ExUseSharedGroupItemPacket(int itemId, int group, long remainingMs, int reuseMs) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Extended);
        writer.WriteInt16((short)ExtendedGameServerOpcodes.ExUseSharedGroupItem);
        writer.WriteInt32(itemId);
        writer.WriteInt32(group);
        writer.WriteInt32((int)(remainingMs / 1000));
        writer.WriteInt32(reuseMs / 1000);
        return true;
    }
}

/// <summary>
/// The answer to choosing the item to enchant. The result is the item's object id, or zero when the scroll does not fit it. The reference's
/// <c>ExPutEnchantTargetItemResult</c>.
/// </summary>
internal sealed class ExPutEnchantTargetItemResultPacket(int result) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Extended);
        writer.WriteInt16((short)ExtendedGameServerOpcodes.ExPutEnchantTargetItemResult);
        writer.WriteInt32(result);
        return true;
    }
}

/// <summary>
/// The answer to choosing the support item. The result is the support item's object id, or zero when it does not fit. The reference's
/// <c>ExPutEnchantSupportItemResult</c>.
/// </summary>
internal sealed class ExPutEnchantSupportItemResultPacket(int result) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Extended);
        writer.WriteInt16((short)ExtendedGameServerOpcodes.ExPutEnchantSupportItemResult);
        writer.WriteInt32(result);
        return true;
    }
}

/// <summary>
/// The elemental stone the character used, shown while it chooses the item to raise. The stone's item id comes first, then one flag for each of the six
/// elements, then the highest level the stone's kind reaches, as the reference's <c>ExChooseInventoryAttributeItem</c> writes them.
/// </summary>
internal sealed class ExChooseInventoryAttributeItemPacket(int itemId, int element, int maxLevel) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Extended);
        writer.WriteInt16((short)ExtendedGameServerOpcodes.ExChooseInventoryAttributeItem);
        writer.WriteInt32(itemId);
        for (var candidate = Elements.Fire; candidate <= Elements.Dark; candidate++)
        {
            writer.WriteInt32(candidate == element ? 1 : 0);
        }

        writer.WriteInt32(maxLevel);
        return true;
    }
}

/// <summary>The power an attribute enchant added to the item, as the reference's <c>ExAttributeEnchantResult</c> writes it.</summary>
internal sealed class ExAttributeEnchantResultPacket(int powerToAdd) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Extended);
        writer.WriteInt16((short)ExtendedGameServerOpcodes.ExAttributeEnchantResult);
        writer.WriteInt32(powerToAdd);
        return true;
    }
}

/// <summary>
/// The character died. The reference writes the clan hall, castle, headquarters, fortress, sweep and fixed-resurrection flags after the object id and
/// the teleport flag. The sandbox has no clan, siege or sweeper, and no item that resurrects a character in place, so the flags are zero.
/// </summary>
internal sealed class DiePacket(int objectId, bool canTeleport) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Die);
        writer.WriteInt32(objectId);
        writer.WriteInt32(canTeleport ? 1 : 0);
        for (var flag = 0; flag < 6; flag++)
        {
            writer.WriteInt32(0);
        }

        return true;
    }
}

/// <summary>The character is revived. The packet is sent to the character, and to the characters that see it, which is the character alone here.</summary>
internal sealed class RevivePacket(int objectId) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Revive);
        writer.WriteInt32(objectId);
        return true;
    }
}

/// <summary>
/// The character is moved to a point. The client shows the move at once: the fade flag is zero, so the move is not instant, as in the reference's
/// teleport to the village.
/// </summary>
internal sealed class TeleportToLocationPacket(int objectId, int x, int y, int z, int heading) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.TeleportToLocation);
        writer.WriteInt32(objectId);
        writer.WriteInt32(x);
        writer.WriteInt32(y);
        writer.WriteInt32(z);
        writer.WriteInt32(0); // the fade (zero) or instant (one) flag
        writer.WriteInt32(heading);
        return true;
    }
}

/// <summary>
/// The place the server has for a character, sent when the client's report is corrected. The client moves the character to it. The packet carries the
/// object id, the point and the heading.
/// </summary>
internal sealed class ValidateLocationPacket(int objectId, Location location) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.ValidateLocation);
        writer.WriteInt32(objectId);
        writer.WriteInt32(location.X);
        writer.WriteInt32(location.Y);
        writer.WriteInt32(location.Z);
        writer.WriteInt32(location.Heading);
        return true;
    }
}
