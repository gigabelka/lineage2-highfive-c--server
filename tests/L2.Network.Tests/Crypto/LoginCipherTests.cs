using System.Buffers.Binary;
using FluentAssertions;
using L2.Commons.Crypto;
using L2.Network.Crypto;
using L2.Network.Tests.Support;
using Xunit;

namespace L2.Network.Tests.Crypto;

/// <remarks>
/// The dynamic vector comes from the reference <c>LoginEncryption</c>, run unchanged with session key 00..0f. The static phase
/// is decoded by <see cref="ClientSide.DecodeStaticPhase"/>, which is the client's side of the protocol.
/// </remarks>
public sealed class LoginCipherTests
{
    private const int XorKey = 0x12345678;

    [Fact]
    public void Init_sized_payload_takes_a_static_phase_of_192_bytes()
    {
        var cipher = new LoginCipher(ClientSide.SessionKey(), () => XorKey);

        cipher.EncryptedSize(170).Should().Be(192, "170 bytes plus the 8-byte static header, padded to a block, plus the 8-byte trailer");
    }

    [Theory]
    [InlineData(1, 16)]
    [InlineData(4, 24)]
    [InlineData(11, 24)]
    [InlineData(12, 32)]
    [InlineData(19, 32)]
    [InlineData(20, 40)]
    [InlineData(28, 48)]
    public void Dynamic_sizes_match_the_reference(int payloadLength, int expected)
    {
        var cipher = DynamicCipher();

        cipher.EncryptedSize(payloadLength).Should().Be(expected, "the reference pads with at least one byte and always adds a trailing block");
    }

    [Fact]
    public void Static_phase_decodes_back_to_the_payload_on_the_client_side()
    {
        var payload = Enumerable.Range(0, 170).Select(value => (byte)(value * 3)).ToArray();
        var cipher = new LoginCipher(ClientSide.SessionKey(), () => XorKey);
        var wire = new byte[cipher.EncryptedSize(payload.Length)];
        payload.CopyTo(wire, 0);

        cipher.Encrypt(wire);
        var decoded = ClientSide.DecodeStaticPhase(wire, XorKey);

        wire.Should().HaveCount(192);
        decoded.AsSpan(0, 170).ToArray().Should().Equal(payload, "the client recovers the payload");
        decoded.AsSpan(170, 14).ToArray().Should().Equal(new byte[14], "the padding decodes to zero");
    }

    [Fact]
    public void Static_phase_places_the_xor_key_before_the_trailing_block()
    {
        var cipher = new LoginCipher(ClientSide.SessionKey(), () => XorKey);
        var wire = new byte[cipher.EncryptedSize(170)];

        cipher.Encrypt(wire);
        var decoded = ClientSide.DecodeStaticPhase(wire, XorKey);

        BinaryPrimitives.ReadInt32LittleEndian(decoded.AsSpan(184, 4)).Should().Be(XorKey);
    }

    [Fact]
    public void Dynamic_packet_matches_the_reference_bytes()
    {
        var cipher = DynamicCipher();
        var wire = new byte[cipher.EncryptedSize(11)];
        Hex.Parse("0b0102030405060708090a").CopyTo(wire, 0);

        cipher.Encrypt(wire);

        Hex.Format(wire).Should().Be("169f9388e828336246ca1ed64e698584c64c7bc13a7412e4");
    }

    [Fact]
    public void Decrypt_accepts_a_frame_built_the_way_the_client_builds_one_and_rejects_a_damaged_one()
    {
        var payload = Enumerable.Range(1, 20).Select(value => (byte)value).ToArray();
        var frame = ClientSide.SessionFrame(payload, DynamicCipher().EncryptedSize(payload.Length));

        var accepted = DynamicCipher().Decrypt(frame);

        accepted.Should().BeTrue();
        frame.AsSpan(0, payload.Length).ToArray().Should().Equal(payload);

        var damaged = ClientSide.SessionFrame(new byte[12], DynamicCipher().EncryptedSize(12));
        damaged[5] ^= 0x10;
        DynamicCipher().Decrypt(damaged).Should().BeFalse("a changed byte breaks the checksum");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(13)]
    public void Decrypt_rejects_lengths_that_are_not_whole_blocks(int length)
    {
        DynamicCipher().Decrypt(new byte[length]).Should().BeFalse();
    }

    /// <summary>A cipher that has passed its static phase, so that the session key is in use.</summary>
    private static LoginCipher DynamicCipher()
    {
        var cipher = new LoginCipher(ClientSide.SessionKey(), () => XorKey);
        cipher.Encrypt(new byte[cipher.EncryptedSize(1)]);
        return cipher;
    }
}
