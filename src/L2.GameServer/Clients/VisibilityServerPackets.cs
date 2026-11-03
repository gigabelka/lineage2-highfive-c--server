#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/serverpackets/{DeleteObject,MoveToLocation,StopMove,CharInfo,AbstractNpcInfo}.java
// (the layout of the packets that show another object to a character, and of the character's and the NPC's info; the NPC info is the NpcInfo of
// AbstractNpcInfo, without the summon and trap variants) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// A packet that shows an object, moves one, or tells the client what it has selected or what it targets. Its payload does not depend on the client it goes
/// to, so <see cref="Payload"/> gives the bytes a test checks without a connection.
/// </summary>
internal abstract class ViewPacket : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        WriteView(writer);
        return true;
    }

    /// <summary>Writes the payload, starting with the opcode.</summary>
    protected abstract void WriteView(PacketWriter writer);

    /// <summary>The payload as the client receives it, before the length header and the encryption.</summary>
    internal byte[] Payload()
    {
        var writer = new PacketWriter();
        WriteView(writer);
        return writer.Written.ToArray();
    }
}

/// <summary>Removes an object from the client's view, as the reference's <c>DeleteObject</c> does. The second int says the object disappears, not that it dismounts.</summary>
internal sealed class DeleteObjectPacket(int objectId) : ViewPacket
{
    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.DeleteObject);
        writer.WriteInt32(objectId);
        writer.WriteInt32(1);
    }
}

/// <summary>
/// Another creature walks to a point, as the reference's <c>MoveToLocation</c> sends it. The origin is taken when the packet is made, so that a step
/// of the walk after that does not change what the client is told.
/// </summary>
internal sealed class CreatureMoveToLocationPacket(Creature creature, int destinationX, int destinationY, int destinationZ) : ViewPacket
{
    private readonly int _objectId = creature.ObjectId;
    private readonly int _x = creature.X;
    private readonly int _y = creature.Y;
    private readonly int _z = creature.Z;

    public override bool CanBeDropped(GameClient client) => true;

    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.MoveToLocation);
        writer.WriteInt32(_objectId);
        writer.WriteInt32(destinationX);
        writer.WriteInt32(destinationY);
        writer.WriteInt32(destinationZ);
        writer.WriteInt32(_x);
        writer.WriteInt32(_y);
        writer.WriteInt32(_z);
    }
}

/// <summary>Another creature has stopped where it stands, as the reference's <c>StopMove</c> sends it. The position is taken when the packet is made.</summary>
internal sealed class CreatureStopMovePacket(Creature creature) : ViewPacket
{
    private readonly int _objectId = creature.ObjectId;
    private readonly int _x = creature.X;
    private readonly int _y = creature.Y;
    private readonly int _z = creature.Z;
    private readonly int _heading = creature.Heading;

    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.StopMove);
        writer.WriteInt32(_objectId);
        writer.WriteInt32(_x);
        writer.WriteInt32(_y);
        writer.WriteInt32(_z);
        writer.WriteInt32(_heading);
    }
}

/// <summary>
/// Another character, as the reference's <c>CharInfo</c> shows it. The sandbox has no sitting, no mount, no private store, no clan crest, no cubics and no
/// abnormal effects, so those fields carry the values the reference writes for a character without them. Its attack and speed values are the port's
/// values, as <c>UserInfo</c> sends them.
/// </summary>
internal sealed class CharInfoPacket(Player player) : ViewPacket
{
    /// <summary>The name colour the reference gives every character by default.</summary>
    private const int DefaultNameColor = 0xFFFFFF;

    /// <summary>The title colour the reference gives every character by default.</summary>
    private const int DefaultTitleColor = 0xECF9A2;

    /// <summary>The reference adds this to the mount's NPC id; with no mount it writes this value.</summary>
    private const int NpcTypeOffset = 1000000;

    /// <summary>The paperdoll slots in the order the reference's character info lists them, the right hand twice, as the reference does.</summary>
    private static readonly int[] PaperdollOrder =
    [
        Paperdoll.Under, Paperdoll.Head, Paperdoll.RightHand, Paperdoll.LeftHand, Paperdoll.Gloves, Paperdoll.Chest, Paperdoll.Legs, Paperdoll.Feet,
        Paperdoll.Cloak, Paperdoll.RightHand, Paperdoll.Hair, Paperdoll.Hair2, Paperdoll.RBracelet, Paperdoll.LBracelet, Paperdoll.Deco1, Paperdoll.Deco2,
        Paperdoll.Deco3, Paperdoll.Deco4, Paperdoll.Deco5, Paperdoll.Deco6, Paperdoll.Belt,
    ];

    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.CharInfo);
        writer.WriteInt32(player.X);
        writer.WriteInt32(player.Y);
        writer.WriteInt32(player.Z);
        writer.WriteInt32(0); // the vehicle the character rides: none
        writer.WriteInt32(player.ObjectId);
        writer.WriteStringZ(player.Name);
        writer.WriteInt32((int)player.Race);
        writer.WriteInt32(player.IsFemale ? 1 : 0);
        writer.WriteInt32(player.BaseClassId);

        // The paperdoll: the displayed item ids, then the augmentations, which the trimmed datapack does not give.
        foreach (var slot in PaperdollOrder)
        {
            writer.WriteInt32(player.Inventory.ItemInSlot(slot)?.Template.Id ?? 0);
        }

        foreach (var _ in PaperdollOrder)
        {
            writer.WriteInt32(0);
        }

        writer.WriteInt32(0); // the talisman slots
        writer.WriteInt32(0); // whether a cloak can be worn
        writer.WriteInt32(0); // the PvP flag
        writer.WriteInt32(player.Karma);
        writer.WriteInt32(player.MAtkSpd);
        writer.WriteInt32((int)player.PAtkSpd);
        writer.WriteInt32(0);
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
        writer.WriteStringZ(player.Title);
        writer.WriteInt32(player.ClanId);
        writer.WriteInt32(0); // the clan crest
        writer.WriteInt32(0); // the ally id
        writer.WriteInt32(0); // the ally crest
        writer.WriteByte(1); // standing: the sandbox has no sitting
        writer.WriteByte((byte)(player.IsRunning ? 1 : 0));
        writer.WriteByte(0); // in combat
        writer.WriteByte((byte)(player.IsDead ? 1 : 0));
        writer.WriteByte(0); // invisible
        writer.WriteByte(0); // the mount type
        writer.WriteByte(0); // the private store type
        writer.WriteInt16(0); // the cubics: none
        writer.WriteByte(0); // in a party-match room
        writer.WriteInt32(0); // the abnormal visual effects
        writer.WriteByte(0); // water (1) or flying mounted (2): neither
        writer.WriteInt16(0); // the recommendations the character has
        writer.WriteInt32(NpcTypeOffset); // the mount's NPC id plus the offset: no mount
        writer.WriteInt32(player.ClassId);
        writer.WriteInt32(0);
        writer.WriteByte(0); // the enchant effect
        writer.WriteByte(0); // the team
        writer.WriteInt32(0); // the large clan crest
        writer.WriteByte(0); // noble
        writer.WriteByte(0); // hero aura
        writer.WriteByte(0); // fishing
        writer.WriteInt32(0); // the fishing point, x
        writer.WriteInt32(0); // the fishing point, y
        writer.WriteInt32(0); // the fishing point, z
        writer.WriteInt32(DefaultNameColor);
        writer.WriteInt32(player.Heading);
        writer.WriteInt32(0); // the pledge class
        writer.WriteInt32(0); // the pledge type
        writer.WriteInt32(DefaultTitleColor);
        writer.WriteInt32(0); // the cursed weapon level
        writer.WriteInt32(0); // the clan reputation
        writer.WriteInt32(0); // the transformation's display id
        writer.WriteInt32(0); // the agathion id
        writer.WriteInt32(1); // the second-generation block, as the reference writes it
        writer.WriteInt32(0); // the abnormal visual effect, special
    }
}

/// <summary>
/// An NPC or a monster, as the reference's <c>NpcInfo</c> shows it. The client names it from its own table of NPC names and titles, so the name and the
/// title are sent empty; the reference does the same unless the template asks for its server-side name. The weapons are none, as the templates of the
/// trimmed datapack do not give them.
/// </summary>
internal sealed class NpcInfoPacket(Npc npc, bool attackable) : ViewPacket
{
    /// <summary>The reference adds this to the template id, as <c>NpcInfo</c> does.</summary>
    private const int NpcTypeOffset = 1000000;

    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.NpcInfo);
        writer.WriteInt32(npc.ObjectId);
        writer.WriteInt32(npc.TemplateId + NpcTypeOffset);
        writer.WriteInt32(attackable ? 1 : 0);
        writer.WriteInt32(npc.X);
        writer.WriteInt32(npc.Y);
        writer.WriteInt32(npc.Z);
        writer.WriteInt32(npc.Heading);
        writer.WriteInt32(0);
        writer.WriteInt32(npc.MAtkSpd);
        writer.WriteInt32((int)npc.PAtkSpd);
        writer.WriteInt32((int)Math.Round(npc.RunSpeed));
        writer.WriteInt32((int)Math.Round(npc.WalkSpeed));
        writer.WriteInt32((int)Math.Round(npc.SwimRunSpeed));
        writer.WriteInt32((int)Math.Round(npc.SwimWalkSpeed));
        writer.WriteInt32(0); // the flying run speed: none
        writer.WriteInt32(0); // the flying walk speed: none
        writer.WriteInt32(0); // the flying run speed, written a second time
        writer.WriteInt32(0); // the flying walk speed, written a second time
        writer.WriteDouble(1.0); // the movement multiplier
        writer.WriteDouble(1.0); // the attack speed multiplier
        writer.WriteDouble(npc.CollisionRadius);
        writer.WriteDouble(npc.CollisionHeight);
        writer.WriteInt32(0); // the right-hand weapon: none
        writer.WriteInt32(0); // the chest: none
        writer.WriteInt32(0); // the left-hand weapon: none
        writer.WriteByte(1); // the name is shown above the NPC
        writer.WriteByte((byte)(npc.IsRunning ? 1 : 0));
        writer.WriteByte(0); // in combat
        writer.WriteByte((byte)(npc.IsDead ? 1 : 0));
        writer.WriteByte(0); // summoned: no
        writer.WriteInt32(-1); // the name's NPC-string id: none
        writer.WriteStringZ(string.Empty); // the name: the client's own table
        writer.WriteInt32(-1); // the title's NPC-string id: none
        writer.WriteStringZ(string.Empty); // the title: the client's own table
        writer.WriteInt32(0); // the title colour: the client's default
        writer.WriteInt32(0); // the PvP flag
        writer.WriteInt32(0); // the karma
        writer.WriteInt32(0); // the abnormal visual effects
        writer.WriteInt32(0); // the clan id
        writer.WriteInt32(0); // the clan crest
        writer.WriteInt32(0); // the ally id
        writer.WriteInt32(0); // the ally crest
        writer.WriteByte(0); // water (1) or flying (2): neither
        writer.WriteByte(0); // the team
        writer.WriteDouble(npc.CollisionRadius);
        writer.WriteDouble(npc.CollisionHeight);
        writer.WriteInt32(0); // the enchant effect
        writer.WriteInt32(0); // flying
        writer.WriteInt32(0);
        writer.WriteInt32(0); // the colour effect
        writer.WriteByte(1); // targetable
        writer.WriteByte(1); // the name is shown
        writer.WriteInt32(0); // the abnormal visual effect, special
        writer.WriteInt32(0); // the display effect
    }
}
