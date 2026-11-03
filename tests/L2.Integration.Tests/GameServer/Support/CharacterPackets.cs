using System.Buffers.Binary;
using System.Text;
using FluentAssertions;

namespace L2.Integration.Tests.GameServer.Support;

/// <summary>
/// The character packets of the client, and the decoders of the server's replies. The decoders follow the field order of the reference's
/// <c>writeImpl</c> methods, so a test that reads a field reads the byte the reference writes there.
/// </summary>
internal static class CharacterPackets
{
    public const byte CharacterSelectionInfo = 0x09;
    public const byte NewCharacterSuccess = 0x0D;
    public const byte CharacterSelected = 0x0B;
    public const byte CharacterCreateSuccess = 0x0F;
    public const byte CharacterCreateFail = 0x10;
    public const byte CharacterDeleteSuccess = 0x1D;
    public const byte ServerClose = 0x20;
    public const byte SsqInfo = 0x73;
    public const byte RestartResponse = 0x71;
    public const byte LeaveWorld = 0x84;

    /// <summary>The paperdoll slots in the order the list writes them: 26 entries, the right hand at positions 8 and 15.</summary>
    public const int PaperdollEntries = 26;

    public static byte[] NewCharacter() => Build(0x13, _ => { });

    /// <summary>The slot, then a short and three words the reference reads and never uses.</summary>
    public static byte[] CharacterSelect(int slot) => Build(0x12, writer =>
    {
        writer.Write(slot);
        writer.Write((short)0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
    });

    public static byte[] CharacterDelete(int slot) => Build(0x0D, writer => writer.Write(slot));

    /// <summary>The request to return from the game to the selection. It has no body.</summary>
    public static byte[] RequestRestart() => Build(0x57, _ => { });

    public static byte[] Logout() => Build(0x00, _ => { });

    public static void ReadLeaveWorld(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(LeaveWorld, "LeaveWorld");
        reader.ExpectEnd();
    }

    /// <summary>
    /// The creation packet: the name in UTF-16LE with its terminator, then the race (0), the sex, the class, six attributes and the three appearance
    /// words, in the order the reference reads them.
    /// </summary>
    public static byte[] CharacterCreate(string name, int classId, bool female, int hairStyle, int hairColor, int face) => Build(0x0C, writer =>
    {
        writer.Write(Encoding.Unicode.GetBytes(name + "\0"));
        writer.Write(0);
        writer.Write(female ? 1 : 0);
        writer.Write(classId);
        for (var attribute = 0; attribute < 6; attribute++)
        {
            writer.Write(40);
        }

        writer.Write(hairStyle);
        writer.Write(hairColor);
        writer.Write(face);
    });

    /// <summary>The reply to a creation that worked: the opcode and the word 1.</summary>
    public static void ExpectCharCreateOk(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(CharacterCreateSuccess, "CharCreateOk");
        reader.Int32().Should().Be(1, "the reference sends the word 1");
        reader.ExpectEnd();
    }

    /// <summary>The reason of a refused creation, as the reply carries it.</summary>
    public static int ReadCharCreateFail(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(CharacterCreateFail, "CharCreateFail");
        var reason = reader.Int32();
        reader.ExpectEnd();
        return reason;
    }

    public sealed record ListedCharacter(
        string Name,
        int ObjectId,
        string Account,
        int SessionId,
        int ClanId,
        int Sex,
        int Race,
        int BaseClassId,
        int X,
        int Y,
        int Z,
        double CurrentHp,
        double CurrentMp,
        int Sp,
        long Exp,
        double Progress,
        int Level,
        int Karma,
        int PkKills,
        int PvpKills,
        int[] Paperdoll,
        double MaxHp,
        double MaxMp,
        int DeleteTimer,
        int ClassId,
        bool Active,
        int WeaponEnchant,
        int Vitality);

    public sealed record CharacterList(int Count, int MaxCharacters, IReadOnlyList<ListedCharacter> Characters);

    public sealed record StartingClass(int Race, int ClassId, int Strength, int Dexterity, int Constitution, int Intelligence, int Wittiness, int Mentality);

    public sealed record SelectedCharacter(
        string Name,
        int ObjectId,
        string Title,
        int SessionId,
        int ClanId,
        int Sex,
        int Race,
        int ClassId,
        int X,
        int Y,
        int Z,
        double CurrentHp,
        double CurrentMp,
        int Sp,
        long Exp,
        int Level,
        int Karma,
        int PkKills,
        int Intelligence,
        int Strength,
        int Constitution,
        int Mentality,
        int Dexterity,
        int Wittiness,
        int GameMinute);

    public static CharacterList ReadCharacterList(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(CharacterSelectionInfo, "CharSelectionInfo");
        var count = reader.Int32();
        var maxCharacters = reader.Int32();
        reader.Byte();

        var characters = new List<ListedCharacter>(count);
        for (var index = 0; index < count; index++)
        {
            var name = reader.StringZ();
            var objectId = reader.Int32();
            var account = reader.StringZ();
            var sessionId = reader.Int32();
            var clanId = reader.Int32();
            reader.Int32(); // builder level
            var sex = reader.Int32();
            var race = reader.Int32();
            var baseClassId = reader.Int32();
            reader.Int32(); // game server name
            var x = reader.Int32();
            var y = reader.Int32();
            var z = reader.Int32();
            var currentHp = reader.Double();
            var currentMp = reader.Double();
            var sp = reader.Int32();
            var exp = reader.Int64();
            var progress = reader.Double();
            var level = reader.Int32();
            var karma = reader.Int32();
            var pkKills = reader.Int32();
            var pvpKills = reader.Int32();
            reader.Skip(7 * 4);
            var paperdoll = new int[PaperdollEntries];
            for (var entry = 0; entry < PaperdollEntries; entry++)
            {
                paperdoll[entry] = reader.Int32();
            }

            reader.Skip(3 * 4); // hair style, hair colour, face
            var maxHp = reader.Double();
            var maxMp = reader.Double();
            var deleteTimer = reader.Int32();
            var classId = reader.Int32();
            var active = reader.Int32() == 1;
            var weaponEnchant = reader.Byte();
            reader.Skip(4 * 5); // augmentation, transform, pet id, pet level, pet food
            reader.Skip(4); // pet food level
            reader.Skip(8 * 2); // pet hit points and mana points
            var vitality = reader.Int32();

            characters.Add(new ListedCharacter(
                name, objectId, account, sessionId, clanId, sex, race, baseClassId, x, y, z, currentHp, currentMp, sp, exp, progress, level,
                karma, pkKills, pvpKills, paperdoll, maxHp, maxMp, deleteTimer, classId, active, weaponEnchant, vitality));
        }

        reader.ExpectEnd();
        return new CharacterList(count, maxCharacters, characters);
    }

    public static IReadOnlyList<StartingClass> ReadNewCharacterSuccess(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(NewCharacterSuccess, "NewCharacterSuccess");
        var count = reader.Int32();

        var classes = new List<StartingClass>(count);
        for (var index = 0; index < count; index++)
        {
            var race = reader.Int32();
            var classId = reader.Int32();
            var strength = ReadStat(reader);
            var dexterity = ReadStat(reader);
            var constitution = ReadStat(reader);
            var intelligence = ReadStat(reader);
            var wittiness = ReadStat(reader);
            var mentality = ReadStat(reader);
            classes.Add(new StartingClass(race, classId, strength, dexterity, constitution, intelligence, wittiness, mentality));
        }

        reader.ExpectEnd();
        return classes;
    }

    public static SelectedCharacter ReadCharacterSelected(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(CharacterSelected, "CharSelected");
        var name = reader.StringZ();
        var objectId = reader.Int32();
        var title = reader.StringZ();
        var sessionId = reader.Int32();
        var clanId = reader.Int32();
        reader.Int32(); // zero
        var sex = reader.Int32();
        var race = reader.Int32();
        var classId = reader.Int32();
        reader.Int32(); // active
        var x = reader.Int32();
        var y = reader.Int32();
        var z = reader.Int32();
        var currentHp = reader.Double();
        var currentMp = reader.Double();
        var sp = reader.Int32();
        var exp = reader.Int64();
        var level = reader.Int32();
        var karma = reader.Int32();
        var pkKills = reader.Int32();
        var intelligence = reader.Int32();
        var strength = reader.Int32();
        var constitution = reader.Int32();
        var mentality = reader.Int32();
        var dexterity = reader.Int32();
        var wittiness = reader.Int32();
        var gameMinute = reader.Int32();
        reader.Int32(); // zero
        reader.Int32(); // class again
        reader.Skip(4 * 4); // four zeros
        reader.Skip(64);
        reader.Int32(); // zero

        reader.ExpectEnd();
        return new SelectedCharacter(
            name, objectId, title, sessionId, clanId, sex, race, classId, x, y, z, currentHp, currentMp, sp, exp, level, karma, pkKills,
            intelligence, strength, constitution, mentality, dexterity, wittiness, gameMinute);
    }

    public static void ExpectSsqInfo(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(SsqInfo, "SSQInfo");
        reader.Int16().Should().Be(256, "no seal has a winner in the sandbox");
        reader.ExpectEnd();
    }

    /// <summary>The reply to a restart: the opcode and the word, which is 1 when the character returns to the selection.</summary>
    public static bool ReadRestartResponse(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(RestartResponse, "RestartResponse");
        var accepted = reader.Int32() != 0;
        reader.ExpectEnd();
        return accepted;
    }

    private static int ReadStat(PayloadReader reader)
    {
        reader.Int32().Should().Be(0x46, "the reference writes the constant 0x46 before each attribute");
        var value = reader.Int32();
        reader.Int32().Should().Be(0x0A, "the reference writes the constant 0x0A after each attribute");
        return value;
    }

    private static byte[] Build(byte opcode, Action<BinaryWriter> body)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(opcode);
            body(writer);
        }

        return stream.ToArray();
    }
}

/// <summary>Reads the little-endian fields of a server packet in order. Reading past the end throws, so a short packet fails the test.</summary>
internal sealed class PayloadReader(byte[] payload)
{
    private int _position;

    public byte Byte() => Take(1)[0];

    public short Int16() => BinaryPrimitives.ReadInt16LittleEndian(Take(2));

    public int Int32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));

    public long Int64() => BinaryPrimitives.ReadInt64LittleEndian(Take(8));

    public double Double() => BitConverter.Int64BitsToDouble(Int64());

    public string StringZ()
    {
        var builder = new StringBuilder();
        while (true)
        {
            var unit = BinaryPrimitives.ReadUInt16LittleEndian(Take(2));
            if (unit == 0)
            {
                return builder.ToString();
            }

            builder.Append((char)unit);
        }
    }

    public void Skip(int count) => Take(count);

    public void ExpectOpcode(byte expected, string name)
    {
        var opcode = Byte();
        if (opcode != expected)
        {
            throw new InvalidDataException($"The reply was opcode 0x{opcode:X2}, not {name} 0x{expected:X2}.");
        }
    }

    /// <summary>Fails when the packet has bytes the decoder did not read, so a field that is missing from the decoder is noticed.</summary>
    public void ExpectEnd()
    {
        if (_position != payload.Length)
        {
            throw new InvalidDataException($"{payload.Length - _position} bytes of the packet were not read.");
        }
    }

    private ReadOnlySpan<byte> Take(int count)
    {
        if (_position + count > payload.Length)
        {
            throw new InvalidDataException("The packet ended before the decoder read every field.");
        }

        var slice = payload.AsSpan(_position, count);
        _position += count;
        return slice;
    }
}
