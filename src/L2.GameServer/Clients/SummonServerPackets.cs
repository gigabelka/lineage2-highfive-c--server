#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/serverpackets/PetInfo.java and the SummonInfo of AbstractNpcInfo.java (the layouts of
// a summon as its owner sees it and as the other characters see it) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// A servitor as its owner sees it, as the reference's <c>PetInfo</c> shows it. The reference writes the summon's own stats and the time it has left,
/// and the port writes the same fields from the servitor. The owner's name is the title. The value of the packet is the default one: the port does not
/// play the summon animation, so the reference's "summoned" value is not sent.
/// </summary>
internal sealed class PetInfoPacket(Servitor servitor) : ViewPacket
{
    /// <summary>The summon type the reference gives a servitor. A pet has the type two.</summary>
    private const int ServitorSummonType = 1;

    /// <summary>The reference adds this to the template id, as <c>NpcInfo</c> does.</summary>
    private const int NpcTypeOffset = 1000000;

    /// <summary>The reference's value for a summon shown as it is, not as it is summoned.</summary>
    private const int DefaultValue = 1;

    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.PetInfo);
        writer.WriteInt32(ServitorSummonType);
        writer.WriteInt32(servitor.ObjectId);
        writer.WriteInt32(servitor.Template.Id + NpcTypeOffset);
        writer.WriteInt32(0); // attackable: the owner's own summon is not
        writer.WriteInt32(servitor.X);
        writer.WriteInt32(servitor.Y);
        writer.WriteInt32(servitor.Z);
        writer.WriteInt32(servitor.Heading);
        writer.WriteInt32(0);
        writer.WriteInt32(servitor.MAtkSpd);
        writer.WriteInt32((int)servitor.PAtkSpd);
        writer.WriteInt32((int)Math.Round(servitor.RunSpeed));
        writer.WriteInt32((int)Math.Round(servitor.WalkSpeed));
        writer.WriteInt32((int)Math.Round(servitor.SwimRunSpeed));
        writer.WriteInt32((int)Math.Round(servitor.SwimWalkSpeed));
        writer.WriteInt32(0); // the flying run speed: none
        writer.WriteInt32(0); // the flying walk speed: none
        writer.WriteInt32(0); // the flying run speed, written a second time
        writer.WriteInt32(0); // the flying walk speed, written a second time
        writer.WriteDouble(1.0); // the movement multiplier
        writer.WriteDouble(1.0); // the attack speed multiplier
        writer.WriteDouble(servitor.Template.CollisionRadius);
        writer.WriteDouble(servitor.Template.CollisionHeight);
        writer.WriteInt32(0); // the right-hand weapon: none
        writer.WriteInt32(0); // the chest: none
        writer.WriteInt32(0); // the left-hand weapon: none
        writer.WriteByte(1); // the owner is named
        writer.WriteByte((byte)(servitor.IsRunning ? 1 : 0));
        writer.WriteByte(0); // in combat
        writer.WriteByte((byte)(servitor.IsDead ? 1 : 0));
        writer.WriteByte(DefaultValue);
        writer.WriteInt32(-1); // the name's NPC-string id: none
        writer.WriteStringZ(string.Empty); // the name: the client's own table
        writer.WriteInt32(-1); // the title's NPC-string id: none
        writer.WriteStringZ(servitor.Owner.Name); // the title is the owner's name
        writer.WriteInt32(1); // the title colour: the reference's value
        writer.WriteInt32(0); // the PvP flag
        writer.WriteInt32(0); // the karma
        writer.WriteInt32(servitor.LifeTimeRemainingMs); // how fed it is: the time it has left
        writer.WriteInt32(servitor.LifeTimeMs); // the most it can be fed: its whole time
        writer.WriteInt32((int)servitor.CurrentHp);
        writer.WriteInt32(servitor.MaxHp);
        writer.WriteInt32((int)servitor.CurrentMp);
        writer.WriteInt32(servitor.MaxMp);
        writer.WriteInt32(0); // the SP: none
        writer.WriteInt32(servitor.Level);
        writer.WriteInt64(0); // the experience: the port does not give a servitor one
        writer.WriteInt64(0); // the experience of this level
        writer.WriteInt64(0); // the experience of the next level
        writer.WriteInt32(0); // the weight: a servitor carries nothing
        writer.WriteInt32(0); // the most it can carry
        writer.WriteInt32((int)servitor.PAtk(null));
        writer.WriteInt32((int)servitor.PDef(null));
        writer.WriteInt32((int)servitor.MAtk(null, null));
        writer.WriteInt32((int)servitor.MDef(null, null));
        writer.WriteInt32(servitor.Accuracy);
        writer.WriteInt32(servitor.EvasionRate(null));
        writer.WriteInt32(servitor.CriticalHit(null, null));
        writer.WriteInt32((int)servitor.MoveSpeed);
        writer.WriteInt32((int)servitor.PAtkSpd);
        writer.WriteInt32(servitor.MAtkSpd);
        writer.WriteInt32(0); // the abnormal visual effects
        writer.WriteInt16(0); // the mount button: none
        writer.WriteByte(0); // water (1) or flying (2): neither
        writer.WriteInt16(0);
        writer.WriteByte(0); // the team
        writer.WriteInt32(0); // the soulshots per hit: none
        writer.WriteInt32(0); // the spiritshots per hit: none
        writer.WriteInt32(0); // the form
        writer.WriteInt32(0); // the abnormal visual effect, special
    }
}

/// <summary>
/// A servitor as another character sees it, as the reference's <c>SummonInfo</c> (the <c>NpcInfo</c> layout, with the summon's name and its owner's name
/// as the title). The port has no player-versus-player, so the servitor is not attackable by another character.
/// </summary>
internal sealed class SummonInfoPacket(Servitor servitor) : ViewPacket
{
    /// <summary>The reference adds this to the template id, as <c>NpcInfo</c> does.</summary>
    private const int NpcTypeOffset = 1000000;

    /// <summary>The reference's value for a summon shown as it is, not as it is summoned.</summary>
    private const int DefaultValue = 1;

    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.NpcInfo);
        writer.WriteInt32(servitor.ObjectId);
        writer.WriteInt32(servitor.Template.Id + NpcTypeOffset);
        writer.WriteInt32(0); // attackable: no player-versus-player
        writer.WriteInt32(servitor.X);
        writer.WriteInt32(servitor.Y);
        writer.WriteInt32(servitor.Z);
        writer.WriteInt32(servitor.Heading);
        writer.WriteInt32(0);
        writer.WriteInt32(servitor.MAtkSpd);
        writer.WriteInt32((int)servitor.PAtkSpd);
        writer.WriteInt32((int)Math.Round(servitor.RunSpeed));
        writer.WriteInt32((int)Math.Round(servitor.WalkSpeed));
        writer.WriteInt32((int)Math.Round(servitor.SwimRunSpeed));
        writer.WriteInt32((int)Math.Round(servitor.SwimWalkSpeed));
        writer.WriteInt32(0); // the flying run speed: none
        writer.WriteInt32(0); // the flying walk speed: none
        writer.WriteInt32(0); // the flying run speed, written a second time
        writer.WriteInt32(0); // the flying walk speed, written a second time
        writer.WriteDouble(1.0); // the movement multiplier
        writer.WriteDouble(1.0); // the attack speed multiplier
        writer.WriteDouble(servitor.Template.CollisionRadius);
        writer.WriteDouble(servitor.Template.CollisionHeight);
        writer.WriteInt32(0); // the right-hand weapon: none
        writer.WriteInt32(0); // the chest: none
        writer.WriteInt32(0); // the left-hand weapon: none
        writer.WriteByte(1); // the name is shown above the summon
        writer.WriteByte(1); // always running, as the reference writes it
        writer.WriteByte(0); // in combat
        writer.WriteByte((byte)(servitor.IsDead ? 1 : 0));
        writer.WriteByte(DefaultValue);
        writer.WriteInt32(-1); // the name's NPC-string id: none
        writer.WriteStringZ(servitor.Name);
        writer.WriteInt32(-1); // the title's NPC-string id: none
        writer.WriteStringZ(servitor.Owner.Name);
        writer.WriteInt32(1); // the title colour: the reference's value
        writer.WriteInt32(0); // the PvP flag
        writer.WriteInt32(0); // the karma
        writer.WriteInt32(0); // the abnormal visual effects
        writer.WriteInt32(0); // the clan id
        writer.WriteInt32(0); // the clan crest
        writer.WriteInt32(0); // the ally id
        writer.WriteInt32(0); // the ally crest
        writer.WriteByte(0); // water (1) or flying (2): neither
        writer.WriteByte(0); // the team
        writer.WriteDouble(servitor.Template.CollisionRadius);
        writer.WriteDouble(servitor.Template.CollisionHeight);
        writer.WriteInt32(0); // the enchant effect
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteInt32(0); // the form
        writer.WriteByte(1);
        writer.WriteByte(1);
        writer.WriteInt32(0); // the abnormal visual effect, special
    }
}
