#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/NewCharacter.java, CharacterSelect.java and CharacterDelete.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>The client asks for the templates of the creation screen. The packet has no body.</summary>
internal sealed class NewCharacterPacket : ReadablePacket<GameClient>
{
    public override bool Read(ref PacketReader reader) => true;

    public override void Run() => Owner.SendNewCharacterTemplates();
}

/// <summary>
/// The client picks a character by its slot. The reference's packet carries three more words after the slot, which it never reads; the port
/// reads the slot and ignores the rest, and drops the packet when the slot is missing.
/// </summary>
internal sealed class CharacterSelectPacket : ReadablePacket<GameClient>
{
    private int _slot;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int))
        {
            return false;
        }

        _slot = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.SelectCharacter(_slot);
}

/// <summary>The client deletes the character in a slot. The slot is the only field.</summary>
internal sealed class CharacterDeletePacket : ReadablePacket<GameClient>
{
    private int _slot;

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int))
        {
            return false;
        }

        _slot = reader.ReadInt32();
        return true;
    }

    public override void Run() => Owner.DeleteCharacter(_slot);
}
