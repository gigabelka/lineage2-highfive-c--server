// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/Encryption.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Buffers.Binary;

namespace L2.Network.Crypto;

/// <summary>
/// The game client's cipher: a rolling XOR with a 16-byte key, where each byte also depends on the previous ciphertext
/// byte. Bytes 8 to 11 of the key are a little-endian counter that advances by the packet length after every packet, so
/// the two directions must process the same packets in the same order.
/// </summary>
/// <remarks>
/// The first encrypt call only switches the cipher on and changes nothing, so the first packet goes out in clear. Decryption
/// does nothing until that happens. The reference relies on this ordering and so does the client.
/// </remarks>
public sealed class GameCipher : IPacketCipher
{
    private const int KeyLength = 16;
    private const int CounterIndex = 8;

    private readonly byte[] _inKey = new byte[KeyLength];
    private readonly byte[] _outKey = new byte[KeyLength];
    private volatile bool _enabled;

    /// <exception cref="ArgumentException">The key is not 16 bytes long.</exception>
    public GameCipher(ReadOnlySpan<byte> key)
    {
        if (key.Length != KeyLength)
        {
            throw new ArgumentException($"The game cipher key must be {KeyLength} bytes long.", nameof(key));
        }

        key.CopyTo(_inKey);
        key.CopyTo(_outKey);
    }

    /// <inheritdoc />
    public int EncryptedSize(int payloadLength) => payloadLength;

    /// <inheritdoc />
    public void Encrypt(Span<byte> buffer)
    {
        if (!_enabled)
        {
            _enabled = true;
            return;
        }

        if (buffer.IsEmpty)
        {
            return;
        }

        byte previous = 0;
        for (var i = 0; i < buffer.Length; i++)
        {
            previous = (byte)(buffer[i] ^ _outKey[i & 15] ^ previous);
            buffer[i] = previous;
        }

        AdvanceCounter(_outKey, buffer.Length);
    }

    /// <inheritdoc />
    public bool Decrypt(Span<byte> buffer)
    {
        if (!_enabled || buffer.IsEmpty)
        {
            return true;
        }

        byte last = 0;
        for (var i = 0; i < buffer.Length; i++)
        {
            var encrypted = buffer[i];
            buffer[i] = (byte)(encrypted ^ _inKey[i & 15] ^ last);
            last = encrypted;
        }

        AdvanceCounter(_inKey, buffer.Length);
        return true;
    }

    private static void AdvanceCounter(byte[] key, int size)
    {
        var counter = BinaryPrimitives.ReadUInt32LittleEndian(key.AsSpan(CounterIndex)) + unchecked((uint)size);
        BinaryPrimitives.WriteUInt32LittleEndian(key.AsSpan(CounterIndex), counter);
    }
}
