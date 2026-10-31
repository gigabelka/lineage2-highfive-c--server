// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/GameServerThread.java (sendPacket and the receive loop) and java/org/l2jmobius/gameserver/LoginServerThread.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Buffers.Binary;
using L2.Commons.Crypto;

namespace L2.Network.Link;

/// <summary>
/// The frame format of the inter-server link. A frame is a two-byte little-endian length that counts the header, then a body
/// that is encrypted with Blowfish in ECB mode. The body holds the payload, a four-byte checksum slot, and zero padding up to a
/// multiple of eight. The checksum is written into the last four bytes of the body before it is encrypted.
/// </summary>
/// <remarks>
/// The reference pads the body only when it is not already a multiple of eight. The client path always adds a block; the link
/// does not. The receiving side only requires the body length to be a multiple of eight.
/// </remarks>
public sealed class LinkCodec
{
    private const int HeaderSize = 2;
    private const int ChecksumSize = 4;
    private const int BlockSize = 8;
    private const int MaxFrameLength = ushort.MaxValue;

    private volatile NewCrypt _crypt = new(LinkProtocol.InitialKey);

    /// <summary>
    /// Switches to a new Blowfish key. Both directions use the current key: the reference keeps one cipher object for the
    /// link, so the key switch applies to what is read and what is written.
    /// </summary>
    public void SwitchKey(ReadOnlySpan<byte> key) => _crypt = new NewCrypt(key);

    /// <summary>Builds one frame from <paramref name="payload"/>, which holds the opcode and the fields.</summary>
    /// <exception cref="LinkProtocolException">The frame would be longer than a 16-bit length can carry.</exception>
    public byte[] Encode(ReadOnlySpan<byte> payload)
    {
        var body = payload.Length + ChecksumSize;
        body += (BlockSize - body % BlockSize) % BlockSize;

        var frameLength = HeaderSize + body;
        if (frameLength > MaxFrameLength)
        {
            throw new LinkProtocolException($"A link frame of {frameLength} bytes does not fit in its 16-bit length.");
        }

        var frame = new byte[frameLength];
        BinaryPrimitives.WriteUInt16LittleEndian(frame, (ushort)frameLength);
        payload.CopyTo(frame.AsSpan(HeaderSize));

        // The slot and the padding are already zero; the checksum overwrites the last four bytes of the body.
        var encrypted = frame.AsSpan(HeaderSize, body);
        NewCrypt.AppendChecksum(encrypted);
        _crypt.Encrypt(encrypted);
        return frame;
    }

    /// <summary>
    /// Reads one frame from the stream and returns its decrypted body. The body still holds the checksum slot and the padding,
    /// so the caller parses its fields and stops at the last one. Returns <c>null</c> when the stream ends before a frame.
    /// </summary>
    /// <exception cref="LinkProtocolException">The length is not valid, or the checksum does not match.</exception>
    public async Task<byte[]?> ReadBodyAsync(Stream stream, CancellationToken cancellationToken)
    {
        var header = new byte[HeaderSize];
        if (await stream.ReadAtLeastAsync(header.AsMemory(), HeaderSize, throwOnEndOfStream: false, cancellationToken) < HeaderSize)
        {
            return null;
        }

        var bodyLength = BinaryPrimitives.ReadUInt16LittleEndian(header) - HeaderSize;
        if (bodyLength <= 0 || bodyLength % BlockSize != 0)
        {
            throw new LinkProtocolException($"A link frame carries {bodyLength} body bytes; it must be a positive multiple of {BlockSize}.");
        }

        var body = new byte[bodyLength];
        await stream.ReadExactlyAsync(body.AsMemory(), cancellationToken);

        _crypt.Decrypt(body);
        if (!NewCrypt.VerifyChecksum(body))
        {
            throw new LinkProtocolException("A link frame failed its checksum.");
        }

        return body;
    }
}
