using FluentAssertions;
using L2.Commons.Crypto;
using Xunit;

namespace L2.Commons.Tests.Crypto;

public sealed class RawRsaTests
{
    [Fact]
    public void The_key_encrypted_with_the_modulus_is_recovered_by_the_private_key()
    {
        using var pair = ScrambledRsaKeyPair.Generate();
        var key = Enumerable.Range(1, 40).Select(value => (byte)value).ToArray();

        var block = RawRsa.EncryptNoPadding(pair.Modulus, key);
        var plain = pair.DecryptNoPadding(block);

        block.Should().HaveCount(ScrambledRsaKeyPair.ModulusLength, "RSA-1024 output is one modulus long");
        plain.AsSpan(0, ScrambledRsaKeyPair.ModulusLength - key.Length).ToArray().Should().OnlyContain(value => value == 0, "the decryption is left-padded");
        plain.AsSpan(ScrambledRsaKeyPair.ModulusLength - key.Length).ToArray().Should().Equal(key);
    }

    [Fact]
    public void A_leading_zero_byte_in_the_modulus_does_not_change_the_result()
    {
        using var pair = ScrambledRsaKeyPair.Generate();
        var signedModulus = new byte[] { 0x00 }.Concat(pair.Modulus).ToArray();
        var data = new byte[] { 0x11, 0x22, 0x33 };

        var fromPlain = RawRsa.EncryptNoPadding(pair.Modulus, data);
        var fromSigned = RawRsa.EncryptNoPadding(signedModulus, data);

        fromSigned.Should().Equal(fromPlain);
    }

    [Fact]
    public void Data_not_smaller_than_the_modulus_is_refused()
    {
        using var pair = ScrambledRsaKeyPair.Generate();

        var encrypt = () => RawRsa.EncryptNoPadding(pair.Modulus, Enumerable.Repeat((byte)0xff, 128).ToArray());

        encrypt.Should().Throw<ArgumentException>();
    }
}
