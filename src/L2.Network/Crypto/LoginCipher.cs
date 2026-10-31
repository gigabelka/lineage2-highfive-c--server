// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/network/LoginEncryption.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Security.Cryptography;
using L2.Commons.Crypto;

namespace L2.Network.Crypto;

/// <summary>
/// The login client's cipher. The first packet the server sends is protected with a fixed key (an XOR pass and then
/// Blowfish with the static key). Every later packet uses the session key that the client receives in that first packet,
/// with an XOR-of-dwords checksum in place of the XOR pass.
/// </summary>
public sealed class LoginCipher : IPacketCipher
{
    private const int BlockSize = BlowfishEngine.BlockSize;
    private const int StaticHeaderSize = 8;
    private const int DynamicHeaderSize = 4;
    private const int TrailerSize = 8;

    private static readonly byte[] StaticKey = [0x6b, 0x60, 0xcb, 0x5b, 0x82, 0xce, 0x90, 0xb1, 0xcc, 0x2b, 0x6c, 0x55, 0x6c, 0x6c, 0x6c, 0x6c];
    private static readonly NewCrypt StaticCrypt = new(StaticKey);

    private readonly NewCrypt _sessionCrypt;
    private readonly Func<int> _xorKeySource;
    private bool _usingStaticKey = true;

    /// <param name="sessionKey">The Blowfish key of this connection, taken from the session key pool.</param>
    /// <param name="xorKeySource">
    /// Supplies the XOR-pass key of the first packet. The default is cryptographically random. Tests pass a fixed value.
    /// </param>
    public LoginCipher(ReadOnlySpan<byte> sessionKey, Func<int>? xorKeySource = null)
    {
        _sessionCrypt = new NewCrypt(sessionKey);
        _xorKeySource = xorKeySource ?? RandomXorKey;
    }

    /// <inheritdoc />
    public int EncryptedSize(int payloadLength)
    {
        var size = payloadLength + (_usingStaticKey ? StaticHeaderSize : DynamicHeaderSize);

        // Always pad by at least one byte, which is a whole block when the size is already aligned.
        size += BlockSize - (size % BlockSize);
        return size + TrailerSize;
    }

    /// <inheritdoc />
    public void Encrypt(Span<byte> buffer)
    {
        if (_usingStaticKey)
        {
            NewCrypt.EncXorPass(buffer, _xorKeySource());
            StaticCrypt.Encrypt(buffer);
            _usingStaticKey = false;
        }
        else
        {
            NewCrypt.AppendChecksum(buffer);
            _sessionCrypt.Encrypt(buffer);
        }
    }

    /// <inheritdoc />
    public bool Decrypt(Span<byte> buffer)
    {
        if (buffer.Length == 0 || buffer.Length % BlockSize != 0)
        {
            return false;
        }

        _sessionCrypt.Decrypt(buffer);
        return NewCrypt.VerifyChecksum(buffer);
    }

    private static int RandomXorKey() => RandomNumberGenerator.GetInt32(int.MinValue, int.MaxValue);
}
