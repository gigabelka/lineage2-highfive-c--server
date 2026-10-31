// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/network/buffer/WriteBuffer.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Buffers.Binary;
using System.Text;

namespace L2.Network.Packets;

/// <summary>
/// Collects the bytes of one outgoing packet. The writer is reused for each packet of a connection: <see cref="Clear"/>
/// resets it without releasing its buffer. The reference pools buffers by size; a per-connection buffer that grows
/// once is what this port does instead.
/// </summary>
public sealed class PacketWriter
{
    private const int InitialCapacity = 256;

    private byte[] _buffer = new byte[InitialCapacity];
    private int _length;

    /// <summary>The number of bytes written so far.</summary>
    public int Length => _length;

    /// <summary>The written bytes. Mutable, so that the write loop can encrypt and write the header in place.</summary>
    public Span<byte> Written => _buffer.AsSpan(0, _length);

    /// <summary>The written bytes as a view that stays valid until the next <see cref="Clear"/> or write.</summary>
    public ReadOnlyMemory<byte> WrittenMemory => new(_buffer, 0, _length);

    public void Clear() => _length = 0;

    public void WriteByte(byte value)
    {
        EnsureCapacity(_length + 1);
        _buffer[_length++] = value;
    }

    public void WriteInt16(short value)
    {
        EnsureCapacity(_length + 2);
        BinaryPrimitives.WriteInt16LittleEndian(_buffer.AsSpan(_length), value);
        _length += 2;
    }

    public void WriteInt32(int value)
    {
        EnsureCapacity(_length + 4);
        BinaryPrimitives.WriteInt32LittleEndian(_buffer.AsSpan(_length), value);
        _length += 4;
    }

    public void WriteInt64(long value)
    {
        EnsureCapacity(_length + 8);
        BinaryPrimitives.WriteInt64LittleEndian(_buffer.AsSpan(_length), value);
        _length += 8;
    }

    /// <summary>Writes an IEEE 754 double, little-endian, as the reference's <c>writeDouble</c> does.</summary>
    public void WriteDouble(double value) => WriteInt64(BitConverter.DoubleToInt64Bits(value));

    public void WriteBytes(ReadOnlySpan<byte> bytes)
    {
        EnsureCapacity(_length + bytes.Length);
        bytes.CopyTo(_buffer.AsSpan(_length));
        _length += bytes.Length;
    }

    /// <summary>Writes UTF-16LE characters followed by a terminating zero character.</summary>
    public void WriteStringZ(string value)
    {
        WriteBytes(Encoding.Unicode.GetBytes(value));
        WriteInt16(0);
    }

    /// <summary>Extends the packet with zero bytes up to <paramref name="length"/>. Used for padding before encryption.</summary>
    public void PadTo(int length)
    {
        if (length <= _length)
        {
            return;
        }

        EnsureCapacity(length);
        _buffer.AsSpan(_length, length - _length).Clear();
        _length = length;
    }

    private void EnsureCapacity(int required)
    {
        if (required <= _buffer.Length)
        {
            return;
        }

        var capacity = _buffer.Length;
        while (capacity < required)
        {
            capacity *= 2;
        }

        Array.Resize(ref _buffer, capacity);
    }
}
