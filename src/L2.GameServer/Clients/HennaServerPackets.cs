#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/serverpackets/{HennaInfo,HennaEquipList,HennaItemDrawInfo,HennaRemoveList,
// HennaItemRemoveInfo}.java (the five packets of the henna window) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// The hennas the character wears: the six attribute bonuses, the three slots and the dye of each worn henna. The reference sends it when the character
/// enters the world and after each change. The reference's <c>HennaInfo</c>.
/// </summary>
internal sealed class HennaInfoPacket(Player player) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.HennaInfo);
        writer.WriteByte((byte)player.HennaBonus(BaseStat.Intelligence));
        writer.WriteByte((byte)player.HennaBonus(BaseStat.Strength));
        writer.WriteByte((byte)player.HennaBonus(BaseStat.Constitution));
        writer.WriteByte((byte)player.HennaBonus(BaseStat.Mentality));
        writer.WriteByte((byte)player.HennaBonus(BaseStat.Dexterity));
        writer.WriteByte((byte)player.HennaBonus(BaseStat.Wittiness));
        writer.WriteInt32(Player.HennaSlotCount);
        var worn = player.HennaSlots.Where(henna => henna is not null).ToList();
        writer.WriteInt32(worn.Count);
        foreach (var henna in worn)
        {
            writer.WriteInt32(henna!.DyeId);
            writer.WriteInt32(1);
        }

        return true;
    }
}

/// <summary>
/// The hennas the character may draw: its Adena, the three slots, and each henna the class may wear and whose dye it carries, with the dyes and Adena it
/// costs. The reference writes the whole list's count and then skips the hennas whose dye is missing, which leaves the count wrong; the port keeps only
/// the entries it writes and counts those.
/// </summary>
internal sealed class HennaEquipListPacket(Player player, IReadOnlyList<Henna> hennas) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        var drawable = hennas.Where(henna => player.Inventory.FindByItemId(henna.DyeItemId) is not null).ToList();
        writer.WriteByte(GameServerOpcodes.HennaEquipList);
        writer.WriteInt64(player.Adena);
        writer.WriteInt32(Player.HennaSlotCount);
        writer.WriteInt32(drawable.Count);
        foreach (var henna in drawable)
        {
            writer.WriteInt32(henna.DyeId);
            writer.WriteInt32(henna.DyeItemId);
            writer.WriteInt64(henna.WearCount);
            writer.WriteInt64(henna.WearFee);
            writer.WriteInt32(henna.IsAllowedFor(player.ClassId) ? 1 : 0);
        }

        return true;
    }
}

/// <summary>
/// One henna the character may draw: its id, the dye and their cost, whether the class may wear it, the Adena, and the six attributes now and with the
/// henna. The reference's <c>HennaItemDrawInfo</c>.
/// </summary>
internal sealed class HennaItemDrawInfoPacket(Player player, Henna henna) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.HennaItemDrawInfo);
        writer.WriteInt32(henna.DyeId);
        writer.WriteInt32(henna.DyeItemId);
        writer.WriteInt64(henna.WearCount);
        writer.WriteInt64(henna.WearFee);
        writer.WriteInt32(henna.IsAllowedFor(player.ClassId) ? 1 : 0);
        writer.WriteInt64(player.Adena);
        WriteAttributes(writer, player, henna, sign: 1);
        return true;
    }

    internal static void WriteAttributes(PacketWriter writer, Player player, Henna henna, int sign)
    {
        writer.WriteInt32(player.Intelligence);
        writer.WriteByte((byte)(player.Intelligence + (sign * henna.Intelligence)));
        writer.WriteInt32(player.Strength);
        writer.WriteByte((byte)(player.Strength + (sign * henna.Strength)));
        writer.WriteInt32(player.Constitution);
        writer.WriteByte((byte)(player.Constitution + (sign * henna.Constitution)));
        writer.WriteInt32(player.Mentality);
        writer.WriteByte((byte)(player.Mentality + (sign * henna.Mentality)));
        writer.WriteInt32(player.Dexterity);
        writer.WriteByte((byte)(player.Dexterity + (sign * henna.Dexterity)));
        writer.WriteInt32(player.Wittiness);
        writer.WriteByte((byte)(player.Wittiness + (sign * henna.Wittiness)));
    }
}

/// <summary>
/// The hennas the character wears, as the list of the ones it may remove, with the dyes and Adena each gives back. The reference's <c>HennaRemoveList</c>.
/// </summary>
internal sealed class HennaRemoveListPacket(Player player) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        var worn = player.HennaSlots.Where(henna => henna is not null).ToList();
        writer.WriteByte(GameServerOpcodes.HennaRemoveList);
        writer.WriteInt64(player.Adena);
        writer.WriteInt32(0);
        writer.WriteInt32(worn.Count);
        foreach (var henna in worn)
        {
            writer.WriteInt32(henna!.DyeId);
            writer.WriteInt32(henna.DyeItemId);
            writer.WriteInt32(henna.CancelCount);
            writer.WriteInt32(0);
            writer.WriteInt32((int)henna.CancelFee);
            writer.WriteInt32(0);
            writer.WriteInt32(1);
        }

        return true;
    }
}

/// <summary>
/// One worn henna, as the window of its removal shows it: the dyes and Adena the removal gives or takes, and the six attributes now and without it. The
/// reference's <c>HennaItemRemoveInfo</c>.
/// </summary>
internal sealed class HennaItemRemoveInfoPacket(Player player, Henna henna) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.HennaItemRemoveInfo);
        writer.WriteInt32(henna.DyeId);
        writer.WriteInt32(henna.DyeItemId);
        writer.WriteInt64(henna.CancelCount);
        writer.WriteInt64(henna.CancelFee);
        writer.WriteInt32(henna.IsAllowedFor(player.ClassId) ? 1 : 0);
        writer.WriteInt64(player.Adena);
        HennaItemDrawInfoPacket.WriteAttributes(writer, player, henna, sign: -1);
        return true;
    }
}
