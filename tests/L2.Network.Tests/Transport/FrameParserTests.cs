using System.Buffers;
using FluentAssertions;
using L2.Network.Transport;
using Xunit;

namespace L2.Network.Tests.Transport;

public sealed class FrameParserTests
{
    [Fact]
    public void A_single_header_byte_is_incomplete_and_nothing_is_consumed()
    {
        var remaining = Sequence([0x05]);

        var kind = FrameParser.Next(ref remaining, out _);

        kind.Should().Be(FrameKind.Incomplete);
        remaining.Length.Should().Be(1);
    }

    [Fact]
    public void A_complete_frame_yields_its_payload_and_is_consumed()
    {
        var remaining = Sequence([0x04, 0x00, 0xaa, 0xbb, 0x03, 0x00, 0xcc]);

        var first = FrameParser.Next(ref remaining, out var payload);
        var second = FrameParser.Next(ref remaining, out var next);

        first.Should().Be(FrameKind.Payload);
        payload.ToArray().Should().Equal(0xaa, 0xbb);
        second.Should().Be(FrameKind.Payload);
        next.ToArray().Should().Equal(0xcc);
        remaining.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public void Headers_that_cover_no_payload_are_keep_alives_and_consume_two_bytes()
    {
        var remaining = Sequence([0x00, 0x00, 0x02, 0x00, 0x03, 0x00, 0x01]);

        FrameParser.Next(ref remaining, out _).Should().Be(FrameKind.KeepAlive);
        FrameParser.Next(ref remaining, out _).Should().Be(FrameKind.KeepAlive);
        FrameParser.Next(ref remaining, out var payload).Should().Be(FrameKind.Payload);
        payload.ToArray().Should().Equal(0x01);
    }

    [Fact]
    public void A_frame_whose_payload_has_not_fully_arrived_is_incomplete_and_nothing_is_consumed()
    {
        var remaining = Sequence([0x05, 0x00, 0x01, 0x02]);

        var kind = FrameParser.Next(ref remaining, out _);

        kind.Should().Be(FrameKind.Incomplete);
        remaining.Length.Should().Be(4, "the header says five bytes of payload are due, and the frame is not taken until all arrive");
    }

    [Fact]
    public void A_frame_split_across_segments_is_reassembled()
    {
        var remaining = Sequence([0x04], [0x00, 0xaa], [0xbb]);

        var kind = FrameParser.Next(ref remaining, out var payload);

        kind.Should().Be(FrameKind.Payload);
        payload.ToArray().Should().Equal(0xaa, 0xbb);
    }

    [Fact]
    public void The_largest_frame_carries_65533_payload_bytes()
    {
        var bytes = new byte[65535];
        bytes[0] = 0xff;
        bytes[1] = 0xff;
        var remaining = new ReadOnlySequence<byte>(bytes);

        var kind = FrameParser.Next(ref remaining, out var payload);

        kind.Should().Be(FrameKind.Payload);
        payload.Length.Should().Be(65533);
    }

    private sealed class Segment : ReadOnlySequenceSegment<byte>
    {
        public Segment(byte[] data, long runningIndex)
        {
            Memory = data;
            RunningIndex = runningIndex;
        }

        public Segment Append(byte[] data)
        {
            var next = new Segment(data, RunningIndex + Memory.Length);
            Next = next;
            return next;
        }
    }

    /// <summary>Builds a sequence with one segment per array, so that the parser sees data that arrives in pieces.</summary>
    private static ReadOnlySequence<byte> Sequence(params byte[][] parts)
    {
        var first = new Segment(parts[0], 0);
        var last = first;
        foreach (var part in parts.Skip(1))
        {
            last = last.Append(part);
        }

        return new ReadOnlySequence<byte>(first, 0, last, last.Memory.Length);
    }
}
