#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/NewCharacter.java, CharacterCreate.java, CharacterSelect.java, CharacterDelete.java and RequestRestart.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Characters;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>The client asks for the templates of the creation screen. The packet has no body.</summary>
internal sealed class NewCharacterPacket : ReadablePacket<GameClient>
{
    public override bool Read(ref PacketReader reader) => true;

    public override void Run() => Owner.SendNewCharacterTemplates();
}

/// <summary>
/// The client creates a character. The reference reads a name and then twelve words: the race, which the class gives instead, the sex, the class,
/// six attributes it never uses, and the hair style, the hair colour and the face. The three appearance words are read as the reference's signed
/// bytes. A packet that ends before its words is dropped.
/// </summary>
internal sealed class CharacterCreatePacket : ReadablePacket<GameClient>
{
    private const int WordCount = 12;
    private CharacterCreationRequest? _request;

    public override bool Read(ref PacketReader reader)
    {
        var name = reader.ReadStringZ();
        if (reader.Remaining < WordCount * sizeof(int))
        {
            return false;
        }

        reader.ReadInt32(); // race
        var isFemale = reader.ReadInt32() != 0;
        var classId = reader.ReadInt32();
        for (var attribute = 0; attribute < 6; attribute++)
        {
            reader.ReadInt32(); // the six attributes, which the class template gives
        }

        var hairStyle = (sbyte)reader.ReadInt32();
        var hairColor = (sbyte)reader.ReadInt32();
        var face = (sbyte)reader.ReadInt32();
        _request = new CharacterCreationRequest(name, isFemale, classId, hairStyle, hairColor, face);
        return true;
    }

    public override void Run() => Owner.CreateCharacter(_request!);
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

/// <summary>
/// The client returns from the game to the character selection. The packet has no body. The reference refuses the request while the character is
/// enchanting, changing class, trading or in combat; the port has none of those states yet, so it accepts the request from every character in the world.
/// </summary>
internal sealed class RequestRestartPacket : ReadablePacket<GameClient>
{
    public override bool Read(ref PacketReader reader) => true;

    public override void Run() => Owner.RestartToSelection();
}

/// <summary>
/// The client leaves the game from the world. The packet has no body. The client answers the reply by closing the game.
/// </summary>
internal sealed class LogoutPacket : ReadablePacket<GameClient>
{
    public override bool Read(ref PacketReader reader) => true;

    public override void Run() => Owner.LogoutFromGame();
}
