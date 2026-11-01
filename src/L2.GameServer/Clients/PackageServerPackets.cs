#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/serverpackets/{PackageToList,PackageSendableList}.java (the recipients of a freight
// package and the items the sender may send) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Items;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// The other characters of the account a package may be sent to: the number of them, then an object id and a name for each, as the reference's
/// <c>PackageToList</c> writes them.
/// </summary>
internal sealed class PackageToListPacket(IReadOnlyList<(int ObjectId, string Name)> recipients) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.PackageToList);
        writer.WriteInt32(recipients.Count);
        foreach (var (objectId, name) in recipients)
        {
            writer.WriteInt32(objectId);
            writer.WriteStringZ(name);
        }

        return true;
    }
}

/// <summary>
/// The items the character may send as a package to the chosen recipient: the recipient's object id, the Adena the sender carries, the number of items, and
/// each item in the item list's layout followed by its object id, as the reference's <c>PackageSendableList</c> writes them.
/// </summary>
internal sealed class PackageSendableListPacket(int recipientObjectId, long adena, IReadOnlyList<ItemInstance> items) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.PackageSendableList);
        writer.WriteInt32(recipientObjectId);
        writer.WriteInt64(adena);
        writer.WriteInt32(items.Count);
        foreach (var item in items)
        {
            ItemListPacket.WriteItem(writer, item);
            writer.WriteInt32(item.ObjectId);
        }

        return true;
    }
}
