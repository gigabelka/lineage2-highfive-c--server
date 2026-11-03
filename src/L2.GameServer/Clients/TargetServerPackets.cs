#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/serverpackets/{ActionFailed,MyTargetSelected,TargetSelected,TargetUnselected,StatusUpdate}.java
// (the layouts of the refusal of a click, of the selection the character sees, of the selection the others see, of its removal, and of the HP of the
// creature a character targets) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// The refusal of a click or a request, as the reference's <c>ActionFailed</c> sends it: one opcode, which lets the client leave the state in which it
/// waits for an answer.
/// </summary>
internal sealed class ActionFailedPacket : ViewPacket
{
    protected override void WriteView(PacketWriter writer) => writer.WriteByte(GameServerOpcodes.ActionFailed);
}

/// <summary>
/// The character's own selection, as the reference's <c>MyTargetSelected</c> shows it. The colour is the level difference against an attackable creature,
/// which the client shows as the danger of the fight, and zero for anything else.
/// </summary>
internal sealed class MyTargetSelectedPacket(int objectId, int levelDifference) : ViewPacket
{
    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.MyTargetSelected);
        writer.WriteInt32(objectId);
        writer.WriteInt16((short)levelDifference);
        writer.WriteInt32(0);
    }
}

/// <summary>
/// A character has selected an object, as the reference's <c>TargetSelected</c> shows it to the characters that see the selector. The selector's own
/// position goes with it, as the reference writes it.
/// </summary>
internal sealed class TargetSelectedPacket(int selectorObjectId, int targetObjectId, int x, int y, int z) : ViewPacket
{
    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.TargetSelected);
        writer.WriteInt32(selectorObjectId);
        writer.WriteInt32(targetObjectId);
        writer.WriteInt32(x);
        writer.WriteInt32(y);
        writer.WriteInt32(z);
        writer.WriteInt32(0);
    }
}

/// <summary>
/// A creature has no target any more, as the reference's <c>TargetUnselected</c> shows it. The position is the creature's own, taken when the packet
/// is made.
/// </summary>
internal sealed class TargetUnselectedPacket(int objectId, int x, int y, int z) : ViewPacket
{
    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.TargetUnselected);
        writer.WriteInt32(objectId);
        writer.WriteInt32(x);
        writer.WriteInt32(y);
        writer.WriteInt32(z);
        writer.WriteInt32(0);
    }
}

/// <summary>
/// The maximum and the current HP of a creature, as the reference's <c>StatusUpdate</c> sends them to the characters that target it. The values are
/// taken when the packet is made.
/// </summary>
internal sealed class StatusUpdatePacket(Creature creature) : ViewPacket
{
    /// <summary>The attribute the reference names for the maximum HP.</summary>
    private const int MaxHpAttribute = 0x0A;

    /// <summary>The attribute the reference names for the current HP.</summary>
    private const int CurrentHpAttribute = 0x09;

    private readonly int _objectId = creature.ObjectId;
    private readonly int _maxHp = creature.MaxHp;
    private readonly int _currentHp = (int)creature.CurrentHp;

    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.StatusUpdate);
        writer.WriteInt32(_objectId);
        writer.WriteInt32(2);
        writer.WriteInt32(MaxHpAttribute);
        writer.WriteInt32(_maxHp);
        writer.WriteInt32(CurrentHpAttribute);
        writer.WriteInt32(_currentHp);
    }
}
