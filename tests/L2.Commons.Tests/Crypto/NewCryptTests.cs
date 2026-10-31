using FluentAssertions;
using L2.Commons.Crypto;
using L2.Commons.Tests.Support;
using Xunit;

namespace L2.Commons.Tests.Crypto;

/// <remarks>Vectors are from the reference <c>NewCrypt</c>, run unchanged.</remarks>
public sealed class NewCryptTests
{
    private static readonly byte[] StaticKey = Hex.Parse("6b60cb5b82ce90b1cc2b6c556c6c6c6c");

    [Fact]
    public void Append_checksum_writes_the_xor_of_the_leading_dwords_into_the_last_four_bytes()
    {
        var data = Hex.Parse("0102030405060708090a0b0c00000000");

        NewCrypt.AppendChecksum(data);

        Hex.Format(data).Should().Be("0102030405060708090a0b0c0d0e0f00");
    }

    [Fact]
    public void Verify_accepts_data_whose_checksum_was_appended()
    {
        var data = Hex.Parse("0102030405060708090a0b0c00000000");
        NewCrypt.AppendChecksum(data);

        NewCrypt.VerifyChecksum(data).Should().BeTrue();
    }

    [Fact]
    public void Verify_rejects_a_single_changed_byte()
    {
        var data = Hex.Parse("0102030405060708090a0b0c0d0e0f00");

        data[3] ^= 0x01;

        NewCrypt.VerifyChecksum(data).Should().BeFalse();
    }

    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(0)]
    public void Verify_rejects_lengths_that_cannot_hold_a_checksum(int length)
    {
        NewCrypt.VerifyChecksum(new byte[length]).Should().BeFalse("a checksum needs more than one dword and a whole number of dwords");
    }

    [Fact]
    public void Append_rejects_lengths_that_are_not_whole_dwords()
    {
        var append = () => NewCrypt.AppendChecksum(new byte[6]);

        append.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Xor_pass_matches_the_reference()
    {
        var data = Enumerable.Range(0, 24).Select(value => (byte)value).ToArray();

        NewCrypt.EncXorPass(data, 0x12345678);

        Hex.Format(data).Should().Be("00010203785e3c1e8c6d4e2f9c7c5c3c9071523314151617",
            "the key 90715233 is written before the last eight bytes, which are left alone");
    }

    [Fact]
    public void Xor_pass_followed_by_the_static_blowfish_matches_the_reference()
    {
        var data = Enumerable.Range(0, 24).Select(value => (byte)value).ToArray();

        NewCrypt.EncXorPass(data, 0x12345678);
        new NewCrypt(StaticKey).Encrypt(data);

        Hex.Format(data).Should().Be("9404fda99153bdbd5aa3a48f90f939594bd28dd610d7d22b");
    }

    [Fact]
    public void Encrypt_then_decrypt_restores_the_data()
    {
        var crypt = new NewCrypt(Hex.Parse("000102030405060708090a0b0c0d0e0f"));
        var data = Enumerable.Range(0, 32).Select(value => (byte)(value * 5)).ToArray();

        crypt.Encrypt(data);
        crypt.Decrypt(data);

        data.Should().Equal(Enumerable.Range(0, 32).Select(value => (byte)(value * 5)));
    }

    [Fact]
    public void Encrypt_rejects_a_length_that_is_not_whole_blocks()
    {
        var crypt = new NewCrypt(StaticKey);

        var encrypt = () => crypt.Encrypt(new byte[12]);

        encrypt.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Xor_pass_rejects_data_shorter_than_its_trailer()
    {
        var pass = () => NewCrypt.EncXorPass(new byte[7], 1);

        pass.Should().Throw<ArgumentException>();
    }
}
