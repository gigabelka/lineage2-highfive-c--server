// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/network/handler/ReadHandler.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Buffers;
using System.Buffers.Binary;

namespace L2.Network.Transport;

internal enum FrameKind
{
    /// <summary>The bytes of the frame have not all arrived yet. Nothing was consumed.</summary>
    Incomplete,

    /// <summary>A header whose length does not cover any payload. It is skipped, as the reference does for keep-alives.</summary>
    KeepAlive,

    /// <summary>A complete frame. The payload excludes the two-byte header.</summary>
    Payload,
}

/// <summary>Splits a byte stream into frames: a little-endian 16-bit length that counts its own two bytes, then the payload.</summary>
internal static class FrameParser
{
    public const int HeaderSize = 2;

    /// <summary>Takes the next frame from <paramref name="remaining"/>, consuming it when it is complete.</summary>
    public static FrameKind Next(ref ReadOnlySequence<byte> remaining, out ReadOnlySequence<byte> payload)
    {
        payload = default;
        if (remaining.Length < HeaderSize)
        {
            return FrameKind.Incomplete;
        }

        Span<byte> header = stackalloc byte[HeaderSize];
        remaining.Slice(0, HeaderSize).CopyTo(header);
        var length = BinaryPrimitives.ReadUInt16LittleEndian(header);
        if (length <= HeaderSize)
        {
            remaining = remaining.Slice(HeaderSize);
            return FrameKind.KeepAlive;
        }

        if (remaining.Length < length)
        {
            return FrameKind.Incomplete;
        }

        payload = remaining.Slice(HeaderSize, length - HeaderSize);
        remaining = remaining.Slice(length);
        return FrameKind.Payload;
    }
}
