#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/{UseItem,RequestEnchantItem,RequestExTryToPutEnchantTargetItem,
// RequestExTryToPutEnchantSupportItem,RequestExCancelEnchantItem,RequestExEnchantItemAttribute}.java (the packets of using an item, of the three steps of an
// enchant and of the attribute enchant) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// The client uses an item. The packet names the item by its object id and says whether the use was forced; the reference's <c>UseItem</c>. The forced flag
/// is passed on to the item's handler.
/// </summary>
internal sealed class UseItemPacket : ReadablePacket<GameClient>
{
    private int _objectId;
    private bool _ctrlPressed;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < 2 * sizeof(int))
        {
            return false;
        }

        _objectId = reader.ReadInt32();
        _ctrlPressed = reader.ReadInt32() != 0;
        return true;
    }

    public override void Run() => Owner.UseItem(_objectId, _ctrlPressed);
}

/// <summary>
/// The client asks for an enchant attempt on the item it chose. The packet carries the target's object id; the reference's <c>RequestEnchantItem</c> reads a
/// support item's object id after it, which is never filled and is not read here.
/// </summary>
internal sealed class RequestEnchantItemPacket : ReadablePacket<GameClient>
{
    private int _objectId;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int))
        {
            return false;
        }

        _objectId = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.RequestEnchant(_objectId);
}

/// <summary>
/// The client chose the item to enchant with the scroll it used. The packet carries the item's object id; the reference's
/// <c>RequestExTryToPutEnchantTargetItem</c>.
/// </summary>
internal sealed class RequestExTryToPutEnchantTargetItemPacket : ReadablePacket<GameClient>
{
    private int _objectId;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int))
        {
            return false;
        }

        _objectId = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.TryPutEnchantTarget(_objectId);
}

/// <summary>
/// The client chose the support item of the enchant. The packet carries the support item's object id and the target's; the reference's
/// <c>RequestExTryToPutEnchantSupportItem</c>.
/// </summary>
internal sealed class RequestExTryToPutEnchantSupportItemPacket : ReadablePacket<GameClient>
{
    private int _supportObjectId;
    private int _enchantObjectId;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < 2 * sizeof(int))
        {
            return false;
        }

        _supportObjectId = reader.ReadInt32();
        _enchantObjectId = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.TryPutEnchantSupport(_supportObjectId, _enchantObjectId);
}

/// <summary>
/// The client asks for the elemental attribute of an item, with the stone it used earlier. The packet carries the item's object id, and -1 for a cancel; the
/// reference's <c>RequestExEnchantItemAttribute</c>.
/// </summary>
internal sealed class RequestExEnchantItemAttributePacket : ReadablePacket<GameClient>
{
    private int _objectId;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int))
        {
            return false;
        }

        _objectId = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.RequestAttributeEnchant(_objectId);
}

/// <summary>The client cancels the enchant it started with a scroll. The packet carries nothing; the reference's <c>RequestExCancelEnchantItem</c>.</summary>
internal sealed class RequestExCancelEnchantItemPacket : ReadablePacket<GameClient>
{
    public override bool Read(ref PacketReader reader) => true;

    public override void Run() => Owner.CancelEnchant();
}
