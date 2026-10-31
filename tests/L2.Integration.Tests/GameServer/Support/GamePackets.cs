using System.Buffers.Binary;
using System.Text;

namespace L2.Integration.Tests.GameServer.Support;

/// <summary>The packets of the client and the decoders of the server's replies, written from the wire format of the reference.</summary>
internal static class GamePackets
{
    /// <summary>The fields of the key packet the server sends in reply to <c>ProtocolVersion</c>.</summary>
    public sealed record KeyReply(int Result, byte[] Key, int EncryptionFlag, int ServerId);

    public static byte[] ProtocolVersion(int revision) => Build(0x0E, writer => writer.Write(revision));

    /// <summary>The login in UTF-16LE with its terminator, then the play keys in the reference's order: the second play key, the first, and the two login keys.</summary>
    public static byte[] AuthLogin(string login, int playKey1, int playKey2, int loginKey1, int loginKey2) => Build(0x2B, writer =>
    {
        writer.Write(Encoding.Unicode.GetBytes(login + "\0"));
        writer.Write(playKey2);
        writer.Write(playKey1);
        writer.Write(loginKey1);
        writer.Write(loginKey2);
    });

    /// <summary>A packet under the extended opcode, with the given second-level id.</summary>
    public static byte[] Extended(ushort id) => Build(0xD0, writer => writer.Write(id));

    /// <summary>A packet under an opcode the server does not know.</summary>
    public static byte[] Unknown(byte opcode) => Build(opcode, _ => { });

    public static KeyReply ReadKeyReply(byte[] payload)
    {
        if (payload[0] != 0x2E)
        {
            throw new InvalidDataException($"The reply was opcode 0x{payload[0]:X2}, not the key packet 0x2E.");
        }

        return new KeyReply(
            Result: payload[1],
            Key: payload[2..10],
            EncryptionFlag: BinaryPrimitives.ReadInt32LittleEndian(payload.AsSpan(10)),
            ServerId: BinaryPrimitives.ReadInt32LittleEndian(payload.AsSpan(14)));
    }

    /// <summary>The reason of a <c>LoginFail</c>.</summary>
    public static int ReadLoginFailReason(byte[] payload)
    {
        if (payload[0] != 0x0A)
        {
            throw new InvalidDataException($"The reply was opcode 0x{payload[0]:X2}, not LoginFail 0x0A.");
        }

        return BinaryPrimitives.ReadInt32LittleEndian(payload.AsSpan(1));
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
