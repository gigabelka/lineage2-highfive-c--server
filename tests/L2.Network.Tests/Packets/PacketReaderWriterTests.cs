using FluentAssertions;
using L2.Network.Packets;
using Xunit;

namespace L2.Network.Tests.Packets;

public sealed class PacketReaderWriterTests
{
    [Fact]
    public void Writer_stores_integers_little_endian()
    {
        var writer = new PacketWriter();

        writer.WriteInt16(0x0102);
        writer.WriteInt32(0x01020304);
        writer.WriteInt64(1);

        writer.Written.ToArray().Should().Equal(
            0x02, 0x01,
            0x04, 0x03, 0x02, 0x01,
            0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00);
    }

    [Fact]
    public void Writer_stores_doubles_as_little_endian_ieee_754()
    {
        var writer = new PacketWriter();

        writer.WriteDouble(1.0);
        writer.WriteDouble(-2.5);

        writer.Written.ToArray().Should().Equal(
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xF0, 0x3F,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x04, 0xC0);
    }

    [Fact]
    public void Reader_returns_what_the_writer_stored()
    {
        var writer = new PacketWriter();
        writer.WriteByte(7);
        writer.WriteInt16(-2);
        writer.WriteInt32(123456);
        writer.WriteInt64(-9_000_000_000);

        var reader = new PacketReader(writer.Written);

        reader.ReadByte().Should().Be(7);
        reader.ReadInt16().Should().Be(-2);
        reader.ReadInt32().Should().Be(123456);
        reader.ReadInt64().Should().Be(-9_000_000_000);
        reader.Remaining.Should().Be(0);
    }

    [Fact]
    public void Zero_terminated_strings_are_utf16_little_endian()
    {
        var writer = new PacketWriter();

        writer.WriteStringZ("AB");

        writer.Written.ToArray().Should().Equal(0x41, 0x00, 0x42, 0x00, 0x00, 0x00);
        new PacketReader(writer.Written).ReadStringZ().Should().Be("AB");
    }

    [Fact]
    public void Sized_strings_read_their_count_first_and_a_count_of_zero_gives_empty()
    {
        var sized = new byte[] { 0x02, 0x00, 0x41, 0x00, 0x42, 0x00 };
        var empty = new byte[] { 0x00, 0x00 };

        new PacketReader(sized).ReadSizedString().Should().Be("AB");
        new PacketReader(empty).ReadSizedString().Should().BeEmpty();
    }

    [Fact]
    public void Reading_past_the_end_throws_a_malformed_packet_error()
    {
        var data = new byte[] { 0x01, 0x02 };

        Action read = () => ReadInt32From(data);

        read.Should().Throw<MalformedPacketException>();
    }

    [Fact]
    public void Truncated_zero_terminated_string_throws_instead_of_returning_a_fragment()
    {
        var data = new byte[] { 0x41, 0x00, 0x42 };

        Action read = () => ReadStringFrom(data);

        read.Should().Throw<MalformedPacketException>("the reference returns a fragment here; this port reports the error");
    }

    [Fact]
    public void Pad_fills_with_zeros_even_over_bytes_of_an_earlier_packet()
    {
        var writer = new PacketWriter();
        writer.WriteBytes(new byte[] { 0xff, 0xff, 0xff, 0xff, 0xff, 0xff });
        writer.Clear();
        writer.WriteByte(1);

        writer.PadTo(6);

        writer.Written.ToArray().Should().Equal(1, 0, 0, 0, 0, 0);
    }

    [Fact]
    public void Writer_grows_beyond_its_first_buffer()
    {
        var writer = new PacketWriter();
        var bytes = Enumerable.Range(0, 1000).Select(value => (byte)value).ToArray();

        writer.WriteBytes(bytes);

        writer.Length.Should().Be(1000);
        writer.Written.ToArray().Should().Equal(bytes);
    }

    private static void ReadInt32From(byte[] data)
    {
        var reader = new PacketReader(data);
        reader.ReadInt32();
    }

    private static void ReadStringFrom(byte[] data)
    {
        var reader = new PacketReader(data);
        reader.ReadStringZ();
    }
}
