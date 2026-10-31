using FluentAssertions;
using L2.Network.Link;
using L2.Network.Tests.Support;
using Xunit;

namespace L2.Network.Tests.Link;

/// <remarks>
/// The expected frames come from the reference's <c>NewCrypt</c>, compiled without changes and driven through the same steps as
/// <c>GameServerThread.sendPacket</c>: header, payload, checksum slot, padding, <c>appendChecksum(buffer, 2, size)</c>, <c>crypt(buffer, 2, size)</c>.
/// </remarks>
public sealed class LinkCodecTests
{
    [Theory]
    [InlineData("00060100000400000001020304", "1a00fb6f90e6d8512d5b9ec93ccff1bfc58029943f59edab5de6")]
    [InlineData("020142006100720074007a00000000", "1a00688f984711aa289a2687d870397804300e3a17acec437c6f")]
    [InlineData("0a0b0c0d", "0a009e2eb9a0c899ff68")]
    public void Encode_matches_the_reference_frame_for_the_initial_key(string payloadHex, string expectedHex)
    {
        var frame = new LinkCodec().Encode(Hex.Parse(payloadHex));

        Hex.Format(frame).Should().Be(expectedHex, "the reference sends this frame for the same payload and key");
    }

    [Fact]
    public async Task A_frame_decodes_to_its_payload_under_the_same_key()
    {
        var sender = new LinkCodec();
        var receiver = new LinkCodec();
        var payload = new byte[] { 0x02, 1, 2, 3, 4, 5, 6, 7, 8, 9 };

        var body = await receiver.ReadBodyAsync(new MemoryStream(sender.Encode(payload)), CancellationToken.None);

        body.Should().NotBeNull();
        body![..payload.Length].Should().Equal(payload, "the body starts with the payload; the slot and padding follow it");
    }

    [Fact]
    public async Task A_switched_key_applies_to_both_directions()
    {
        var sender = new LinkCodec();
        var receiver = new LinkCodec();
        var key = Enumerable.Range(1, 40).Select(value => (byte)value).ToArray();
        sender.SwitchKey(key);
        receiver.SwitchKey(key);
        var payload = new byte[] { 0x03, 9, 8, 7 };

        var body = await receiver.ReadBodyAsync(new MemoryStream(sender.Encode(payload)), CancellationToken.None);

        body![..payload.Length].Should().Equal(payload);
    }

    [Fact]
    public async Task A_frame_under_another_key_fails_its_checksum()
    {
        var sender = new LinkCodec();
        var receiver = new LinkCodec();
        sender.SwitchKey(Enumerable.Range(1, 40).Select(value => (byte)value).ToArray());

        var read = () => receiver.ReadBodyAsync(new MemoryStream(sender.Encode(new byte[] { 0x01, 0x02 })), CancellationToken.None);

        await read.Should().ThrowAsync<LinkProtocolException>("the receiver is still on the initial key");
    }

    [Fact]
    public void Encode_refuses_a_payload_that_does_not_fit_the_sixteen_bit_length()
    {
        var encode = () => new LinkCodec().Encode(new byte[65531]);

        encode.Should().Throw<LinkProtocolException>();
    }

    [Fact]
    public async Task An_empty_stream_yields_no_frame()
    {
        var body = await new LinkCodec().ReadBodyAsync(new MemoryStream(), CancellationToken.None);

        body.Should().BeNull("the peer closed the link before a frame started");
    }

    [Fact]
    public async Task A_body_that_is_not_a_whole_number_of_blocks_is_refused()
    {
        var read = () => new LinkCodec().ReadBodyAsync(new MemoryStream([0x05, 0x00, 1, 2, 3]), CancellationToken.None);

        await read.Should().ThrowAsync<LinkProtocolException>();
    }

    [Fact]
    public async Task A_frame_cut_short_by_the_peer_is_an_end_of_stream()
    {
        var frame = new LinkCodec().Encode(new byte[] { 0x01, 0x02, 0x03 });
        var read = () => new LinkCodec().ReadBodyAsync(new MemoryStream(frame[..(frame.Length - 3)]), CancellationToken.None);

        await read.Should().ThrowAsync<EndOfStreamException>();
    }
}
