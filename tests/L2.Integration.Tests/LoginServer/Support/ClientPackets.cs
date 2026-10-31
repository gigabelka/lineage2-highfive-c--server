using System.Buffers.Binary;
using System.Text;
using L2.Commons.Crypto;

namespace L2.Integration.Tests.LoginServer.Support;

/// <summary>The packets the client sends, and the reading of the ones it receives.</summary>
internal static class ClientPackets
{
    /// <summary>The game guard check: the session id, then four zero words.</summary>
    public static byte[] GameGuard(int sessionId) => Build(writer =>
    {
        writer.WriteByte(0x07);
        writer.WriteInt32(sessionId);
        for (var index = 0; index < 4; index++)
        {
            writer.WriteInt32(0);
        }
    });

    /// <summary>
    /// The login request in the old format: one RSA block holding the login at 0x5E and the password at 0x6C, encrypted with the
    /// unscrambled modulus. The block is raw RSA with no padding, which is what the client produces.
    /// </summary>
    public static byte[] AuthLogin(byte[] modulus, string login, string password)
    {
        var plain = new byte[128];
        Encoding.UTF8.GetBytes(login).CopyTo(plain.AsSpan(0x5E, 14));
        Encoding.UTF8.GetBytes(password).CopyTo(plain.AsSpan(0x6C, 16));
        var block = RawRsa.EncryptNoPadding(modulus, plain);
        return Build(writer =>
        {
            writer.WriteByte(0x00);
            writer.WriteBytes(block);
        });
    }

    public static byte[] ServerList(int loginOk1, int loginOk2) => Build(writer =>
    {
        writer.WriteByte(0x05);
        writer.WriteInt32(loginOk1);
        writer.WriteInt32(loginOk2);
    });

    public static byte[] ServerLogin(int loginOk1, int loginOk2, byte serverId) => Build(writer =>
    {
        writer.WriteByte(0x02);
        writer.WriteInt32(loginOk1);
        writer.WriteInt32(loginOk2);
        writer.WriteByte(serverId);
    });

    /// <summary>The two words of a packet that carries a login or play pair, starting at the given offset.</summary>
    public static (int First, int Second) ReadPair(byte[] packet, int offset) =>
        (BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(offset)), BinaryPrimitives.ReadInt32LittleEndian(packet.AsSpan(offset + 4)));

    /// <summary>The first server of a server list: its id and whether it shows as up. The layout follows the reference's ServerList.</summary>
    public static (int Count, int Id, bool Up) ReadFirstServer(byte[] list) =>
        (list[1], list[3], list[18] == 1);

    private static byte[] Build(Action<L2.Network.Packets.PacketWriter> write)
    {
        var writer = new L2.Network.Packets.PacketWriter();
        write(writer);
        return writer.Written.ToArray();
    }
}
