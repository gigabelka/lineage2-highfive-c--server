#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/serverpackets/CharSelectionInfo.java, NewCharacterSuccess.java, CharSelected.java, CharCreateOk.java, CharCreateFail.java, CharDeleteSuccess.java, SSQInfo.java, ServerClose.java, RestartResponse.java and LeaveWorld.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// The character list. Each character is written with its look, its position, its vitals and the items it wears. The active character is the
/// one the client selects by default: <paramref name="activeSlot"/>, or, when that is -1, the one that logged in last.
/// </summary>
internal sealed class CharSelectionInfoPacket(
    string account,
    int sessionId,
    IReadOnlyList<CharacterRecord> characters,
    int activeSlot,
    int maxCharacters,
    ExperienceTable experience,
    long nowMilliseconds) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.CharacterSelectionInfo);
        writer.WriteInt32(characters.Count);
        writer.WriteInt32(maxCharacters);
        writer.WriteByte(0);

        var active = activeSlot == -1 ? LastLoggedIn() : activeSlot;
        for (var slot = 0; slot < characters.Count; slot++)
        {
            WriteCharacter(writer, characters[slot], slot == active);
        }

        return true;
    }

    /// <summary>The slot of the character with the latest login. The first one wins a tie, and -1 when no character logged in.</summary>
    private int LastLoggedIn()
    {
        var active = -1;
        long lastAccess = 0;
        for (var slot = 0; slot < characters.Count; slot++)
        {
            if (lastAccess < characters[slot].LastAccess)
            {
                lastAccess = characters[slot].LastAccess;
                active = slot;
            }
        }

        return active;
    }

    private void WriteCharacter(PacketWriter writer, CharacterRecord character, bool isActive)
    {
        writer.WriteStringZ(character.Name);
        writer.WriteInt32(character.ObjectId);
        writer.WriteStringZ(account);
        writer.WriteInt32(sessionId);
        writer.WriteInt32(character.ClanId);
        writer.WriteInt32(0);
        writer.WriteInt32(character.Sex);
        writer.WriteInt32((int)character.Race);
        writer.WriteInt32(character.BaseClassId);
        writer.WriteInt32(1);
        writer.WriteInt32(character.X);
        writer.WriteInt32(character.Y);
        writer.WriteInt32(character.Z);
        writer.WriteDouble(character.CurrentHp);
        writer.WriteDouble(character.CurrentMp);
        writer.WriteInt32((int)character.Sp);
        writer.WriteInt64(character.Exp);
        writer.WriteDouble(experience.ProgressOf(character.Exp, character.Level));
        writer.WriteInt32(character.Level);
        writer.WriteInt32(character.Karma);
        writer.WriteInt32(character.PkKills);
        writer.WriteInt32(character.PvpKills);
        for (var zero = 0; zero < 7; zero++)
        {
            writer.WriteInt32(0);
        }

        foreach (var slot in Paperdoll.ReadOrder)
        {
            writer.WriteInt32(character.Paperdoll.GetValueOrDefault(slot));
        }

        writer.WriteInt32(character.HairStyle);
        writer.WriteInt32(character.HairColor);
        writer.WriteInt32(character.Face);
        writer.WriteDouble(character.MaxHp);
        writer.WriteDouble(character.MaxMp);

        // A banned character (negative access level) shows -1. A pending deletion shows the seconds left, and a normal one shows 0.
        if (character.AccessLevel > -1)
        {
            writer.WriteInt32(character.DeleteTime > 0 ? (int)((character.DeleteTime - nowMilliseconds) / 1000) : 0);
        }
        else
        {
            writer.WriteInt32(-1);
        }

        writer.WriteInt32(character.ClassId);
        writer.WriteInt32(isActive ? 1 : 0);
        writer.WriteByte((byte)Math.Min(character.WeaponEnchant, 127));
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteDouble(0);
        writer.WriteDouble(0);
        writer.WriteInt32(character.VitalityPoints);
    }
}

/// <summary>The starting classes the creation screen offers, in the order the reference lists them. The two Kamael classes are not ported.</summary>
internal sealed class NewCharacterSuccessPacket(IReadOnlyList<PlayerTemplate> templates) : WritablePacket<GameClient>
{
    /// <summary>The class ids of the nine starting classes, in the reference's order.</summary>
    public static readonly int[] StartingClassIds = [0, 10, 18, 25, 31, 38, 44, 49, 53];

    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.NewCharacterSuccess);
        writer.WriteInt32(templates.Count);
        foreach (var template in templates)
        {
            writer.WriteInt32((int)PlayerClasses.Get(template.ClassId).Race);
            writer.WriteInt32(template.ClassId);
            WriteStat(writer, template.Strength);
            WriteStat(writer, template.Dexterity);
            WriteStat(writer, template.Constitution);
            WriteStat(writer, template.Intelligence);
            WriteStat(writer, template.Wittiness);
            WriteStat(writer, template.Mentality);
        }

        return true;
    }

    /// <summary>The reference's creation screen writes each attribute with the constants 0x46 and 0x0A, which the port keeps.</summary>
    private static void WriteStat(PacketWriter writer, int value)
    {
        writer.WriteInt32(0x46);
        writer.WriteInt32(value);
        writer.WriteInt32(0x0A);
    }
}

/// <summary>The character's data for the selection: the name, the look, the attributes and the place it is entered at.</summary>
internal sealed class CharacterSelectedPacket(CharacterRecord character, PlayerTemplate template, int sessionId, int gameMinute) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.CharacterSelected);
        writer.WriteStringZ(character.Name);
        writer.WriteInt32(character.ObjectId);
        writer.WriteStringZ(character.Title);
        writer.WriteInt32(sessionId);
        writer.WriteInt32(character.ClanId);
        writer.WriteInt32(0);
        writer.WriteInt32(character.Sex);
        writer.WriteInt32((int)character.Race);
        writer.WriteInt32(character.ClassId);
        writer.WriteInt32(1);
        writer.WriteInt32(character.X);
        writer.WriteInt32(character.Y);
        writer.WriteInt32(character.Z);
        writer.WriteDouble(character.CurrentHp);
        writer.WriteDouble(character.CurrentMp);
        writer.WriteInt32((int)character.Sp);
        writer.WriteInt64(character.Exp);
        writer.WriteInt32(character.Level);
        writer.WriteInt32(character.Karma);
        writer.WriteInt32(character.PkKills);
        writer.WriteInt32(template.Intelligence);
        writer.WriteInt32(template.Strength);
        writer.WriteInt32(template.Constitution);
        writer.WriteInt32(template.Mentality);
        writer.WriteInt32(template.Dexterity);
        writer.WriteInt32(template.Wittiness);
        writer.WriteInt32(gameMinute % (24 * 60));
        writer.WriteInt32(0);
        writer.WriteInt32(character.ClassId);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteInt32(0);
        writer.WriteBytes(new byte[64]);
        writer.WriteInt32(0);
        return true;
    }
}

/// <summary>The seven-seals state the client expects before the character is entered. The port has no seals, so the state is always 0.</summary>
internal sealed class SsqInfoPacket : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.SsqInfo);
        writer.WriteInt16(256);
        return true;
    }
}

/// <summary>The character was created. The reference sends the word 1 after the opcode, and the packet is the same for every creation.</summary>
internal sealed class CharCreateOkPacket : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.CharacterCreateSuccess);
        writer.WriteInt32(1);
        return true;
    }
}

/// <summary>The character was not created. The packet carries the reason, which the client shows as a message.</summary>
internal sealed class CharCreateFailPacket(CharacterCreationRefusal reason) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.CharacterCreateFail);
        writer.WriteInt32((int)reason);
        return true;
    }
}

/// <summary>The character was deleted, or marked for deletion.</summary>
internal sealed class CharDeleteSuccessPacket : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.CharacterDeleteSuccess);
        return true;
    }
}

/// <summary>The server closes the connection. The reference sends it for a banned character; the packet has no body.</summary>
internal sealed class ServerClosePacket : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.ServerClose);
        return true;
    }
}

/// <summary>The answer to <c>Logout</c>: the client closes the game. The packet has no body.</summary>
internal sealed class LeaveWorldPacket : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.LeaveWorld);
        return true;
    }
}

/// <summary>
/// The answer to <c>RequestRestart</c>: an <c>int</c> that is 1 when the character returns to the selection and 0 when it stays in the world. The port
/// refuses no restart yet, so it always answers 1.
/// </summary>
internal sealed class RestartResponsePacket(bool accepted) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.RestartResponse);
        writer.WriteInt32(accepted ? 1 : 0);
        return true;
    }
}
