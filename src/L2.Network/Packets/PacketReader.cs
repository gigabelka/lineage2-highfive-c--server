// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/network/packet/ReadablePacket.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Buffers.Binary;
using System.Text;

namespace L2.Network.Packets;

/// <summary>
/// Reads the little-endian fields of a decrypted payload. Reads past the end throw <see cref="MalformedPacketException"/>.
/// Unlike the reference's <c>readString</c>, which returns whatever it read before the end, a truncated string is an error
/// here.
/// </summary>
public ref struct PacketReader
{
    private readonly ReadOnlySpan<byte> _buffer;
    private int _position;

    public PacketReader(ReadOnlySpan<byte> buffer)
    {
        _buffer = buffer;
        _position = 0;
    }

    /// <summary>The number of unread bytes.</summary>
    public readonly int Remaining => _buffer.Length - _position;

    public byte ReadByte() => Take(1)[0];

    public short ReadInt16() => BinaryPrimitives.ReadInt16LittleEndian(Take(2));

    public ushort ReadUInt16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));

    public int ReadInt32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));

    public long ReadInt64() => BinaryPrimitives.ReadInt64LittleEndian(Take(8));

    /// <summary>Returns the next <paramref name="count"/> bytes. The span is a view; copy it if it must outlive the payload.</summary>
    public ReadOnlySpan<byte> ReadBytes(int count) => Take(count);

    /// <summary>Reads UTF-16LE characters up to a terminating zero character.</summary>
    public string ReadStringZ()
    {
        var builder = new StringBuilder();
        char character;
        while ((character = (char)ReadUInt16()) != 0)
        {
            builder.Append(character);
        }

        return builder.ToString();
    }

    /// <summary>Reads a character count and then that many UTF-16LE characters. A count of zero or less gives an empty string.</summary>
    public string ReadSizedString()
    {
        var count = ReadInt16();
        return count > 0 ? Encoding.Unicode.GetString(Take(count * 2)) : string.Empty;
    }

    private ReadOnlySpan<byte> Take(int count)
    {
        if (count < 0 || count > Remaining)
        {
            throw new MalformedPacketException($"A read of {count} bytes needs more data than the {Remaining} that remain.");
        }

        var slice = _buffer.Slice(_position, count);
        _position += count;
        return slice;
    }
}
