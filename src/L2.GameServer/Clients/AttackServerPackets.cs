#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/serverpackets/{Attack,AutoAttackStart,AutoAttackStop}.java
// (the layout of a swing with the hit it carries, and of the start and the stop of an automatic attack) (MIT, Copyright (c) 2013 L2jMobius).
// The reference's Hit packs the flags of the hit; the wire layout is the one its Attack writer uses.
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// A creature's swing at another, as the reference's <c>Attack</c> sends it when the attack starts. The packet carries the first hit, the attacker's point,
/// the number of the hits that follow and then those hits, and the target's point. An attack of the port carries one hit, so the number of the hits that
/// follow is zero; the reference's second hit of a dual or a pole attack is not ported. The flags are the reference's packing of the miss, the critical, the
/// shield and the soulshot with the grade of the weapon.
/// </summary>
internal sealed class AttackPacket(Creature attacker, Creature target, int damage, byte flags) : ViewPacket
{
    private readonly int _attackerObjectId = attacker.ObjectId;
    private readonly int _targetObjectId = target.ObjectId;
    private readonly int _attackerX = attacker.X;
    private readonly int _attackerY = attacker.Y;
    private readonly int _attackerZ = attacker.Z;
    private readonly int _targetX = target.X;
    private readonly int _targetY = target.Y;
    private readonly int _targetZ = target.Z;

    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Attack);
        writer.WriteInt32(_attackerObjectId);
        writer.WriteInt32(_targetObjectId);
        writer.WriteInt32(damage);
        writer.WriteByte(flags);
        writer.WriteInt32(_attackerX);
        writer.WriteInt32(_attackerY);
        writer.WriteInt32(_attackerZ);
        writer.WriteInt16(0);
        writer.WriteInt32(_targetX);
        writer.WriteInt32(_targetY);
        writer.WriteInt32(_targetZ);
    }
}

/// <summary>
/// A creature has started its automatic attack, as the reference's <c>AutoAttackStart</c> tells the characters that see it: the client shows the stance of
/// a fighter. The packet names the creature, which the reference passes as what its writers call the target, and it may be dropped.
/// </summary>
internal sealed class AutoAttackStartPacket(int objectId) : ViewPacket
{
    public override bool CanBeDropped(GameClient client) => true;

    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.AutoAttackStart);
        writer.WriteInt32(objectId);
    }
}

/// <summary>A creature has stopped its automatic attack, as the reference's <c>AutoAttackStop</c> tells the characters that see it. It may be dropped.</summary>
internal sealed class AutoAttackStopPacket(int objectId) : ViewPacket
{
    public override bool CanBeDropped(GameClient client) => true;

    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.AutoAttackStop);
        writer.WriteInt32(objectId);
    }
}
