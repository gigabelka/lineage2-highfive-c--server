using System.Buffers.Binary;
using L2.Commons.Crypto;

namespace L2.Network.Tests.Support;

/// <summary>
/// What the login client does with the server's packets, written from the protocol's definitions rather than from the server's
/// code. Used as the other end of the cipher tests.
/// </summary>
internal static class ClientSide
{
    public static readonly byte[] StaticKey = Hex.Parse("6b60cb5b82ce90b1cc2b6c556c6c6c6c");

    public static byte[] SessionKey() => Enumerable.Range(0, 16).Select(value => (byte)value).ToArray();

    /// <summary>
    /// The client's frame for a login packet after the handshake: the payload is zero-padded to the reference size, a checksum
    /// is written into its last dword, and the whole is encrypted with the session key.
    /// </summary>
    public static byte[] SessionFrame(byte[] payload, int paddedLength)
    {
        var frame = new byte[paddedLength];
        payload.CopyTo(frame, 0);
        NewCrypt.AppendChecksum(frame);
        new NewCrypt(SessionKey()).Encrypt(frame);
        return frame;
    }

    /// <summary>
    /// Undoes the static phase of the first server packet: Blowfish with the static key, then the XOR pass. The XOR pass is
    /// inverted from its definition: for each dword in order, <c>key += d</c> and <c>e = d ^ key</c>. The key is written after
    /// the last block, so the blocks are undone from the last to the first, since <c>d = e ^ key_after</c> and
    /// <c>key_before = key_after - d</c>. Undoing every block must arrive back at the initial key.
    /// </summary>
    public static byte[] DecodeStaticPhase(byte[] wire, int initialKey)
    {
        var buffer = (byte[])wire.Clone();
        new NewCrypt(StaticKey).Decrypt(buffer);

        var end = buffer.Length - 8;
        var key = unchecked((uint)BinaryPrimitives.ReadInt32LittleEndian(buffer.AsSpan(end, 4)));
        var decoded = (byte[])buffer.Clone();
        for (var position = end - 4; position >= 4; position -= 4)
        {
            var data = BinaryPrimitives.ReadUInt32LittleEndian(buffer.AsSpan(position, 4)) ^ key;
            BinaryPrimitives.WriteUInt32LittleEndian(decoded.AsSpan(position, 4), data);
            key = unchecked(key - data);
        }

        if (key != unchecked((uint)initialKey))
        {
            throw new InvalidOperationException("Undoing the XOR pass did not arrive at the initial key.");
        }

        return decoded;
    }
}
