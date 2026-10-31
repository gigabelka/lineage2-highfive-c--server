using FluentAssertions;
using L2.Commons.Crypto;
using L2.Commons.Tests.Support;
using Xunit;

namespace L2.Commons.Tests.Crypto;

/// <remarks>
/// The expected values come from the reference Java classes (BlowfishEngine.java, compiled unchanged from the reference
/// tree). They are the standard Blowfish results with the two halves of every block written little-endian, which is the
/// protocol's variant. Example: the standard vector for the all-zero key is 4EF997456198DD78; each 32-bit half is byte
/// reversed, giving 4597F94E 78DD9861.
/// </remarks>
public sealed class BlowfishEngineTests
{
    private static readonly byte[] Plain = Hex.Parse("0001020304050607");

    [Fact]
    public void Matches_the_reference_for_the_standard_all_zero_key()
    {
        var block = Hex.Parse("0000000000000000");

        new BlowfishEngine(Hex.Parse("0000000000000000")).EncryptBlock(block);

        Hex.Format(block).Should().Be("4597f94e78dd9861");
    }

    [Theory]
    [InlineData("FEDCBA9876543210", "67452301efcdab89", "0fabce0a8da2a0c6")]
    [InlineData("0123456789ABCDEF", "1111111111111111", "80c3f96196b08122")]
    [InlineData("000102030405060708090a0b0c0d0e0f", "0001020304050607", "7cbf306dc953226e")]
    public void Matches_the_reference_for_sixteen_byte_keys(string key, string plain, string expected)
    {
        var block = Hex.Parse(plain);

        new BlowfishEngine(Hex.Parse(key)).EncryptBlock(block);

        Hex.Format(block).Should().Be(expected, "the sixteen-byte key path is the one the login server uses for its session keys");
    }

    [Fact]
    public void Matches_the_reference_for_the_static_login_key()
    {
        var block = Plain.ToArray();

        new BlowfishEngine(Hex.Parse("6b60cb5b82ce90b1cc2b6c556c6c6c6c")).EncryptBlock(block);

        Hex.Format(block).Should().Be("458ef8cb40966a79", "the login server encrypts its first packet with this key");
    }

    [Fact]
    public void Matches_the_reference_for_the_twenty_two_byte_link_key()
    {
        // "_;v.]05-31!|+-%xT!^[$" followed by a NUL: the initial key of the login/game link.
        var key = "_;v.]05-31!|+-%xT!^[$\0"u8.ToArray();
        var block = Plain.ToArray();

        new BlowfishEngine(key).EncryptBlock(block);

        Hex.Format(block).Should().Be("6928821bbbce09be");
    }

    [Fact]
    public void Matches_the_reference_for_the_forty_byte_link_key()
    {
        var key = Enumerable.Range(1, 40).Select(value => (byte)value).ToArray();
        var block = Plain.ToArray();

        new BlowfishEngine(key).EncryptBlock(block);

        Hex.Format(block).Should().Be("15be84ededd21dd0");
    }

    [Fact]
    public void Decrypt_inverts_encrypt_for_every_key_length_from_one_to_fifty_six()
    {
        for (var length = 1; length <= 56; length++)
        {
            var key = Enumerable.Range(0, length).Select(value => (byte)(value * 37 + length)).ToArray();
            var engine = new BlowfishEngine(key);
            var block = Plain.ToArray();

            engine.EncryptBlock(block);
            engine.DecryptBlock(block);

            block.Should().Equal(Plain, $"the round trip must hold for a {length}-byte key");
        }
    }

    [Fact]
    public void Empty_key_is_rejected()
    {
        var create = () => new BlowfishEngine([]);

        create.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Block_operations_work_on_the_first_eight_bytes_of_a_longer_span()
    {
        var buffer = new byte[24];
        Plain.CopyTo(buffer, 8);
        var engine = new BlowfishEngine(Hex.Parse("6b60cb5b82ce90b1cc2b6c556c6c6c6c"));

        engine.EncryptBlock(buffer.AsSpan(8));

        Hex.Format(buffer.AsSpan(8, 8)).Should().Be("458ef8cb40966a79");
        buffer.AsSpan(0, 8).ToArray().Should().Equal(new byte[8], "bytes outside the block are left alone");
        buffer.AsSpan(16).ToArray().Should().Equal(new byte[8]);
    }
}
