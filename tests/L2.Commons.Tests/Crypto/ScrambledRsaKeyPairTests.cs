using System.Numerics;
using FluentAssertions;
using L2.Commons.Crypto;
using L2.Commons.Tests.Support;
using Xunit;

namespace L2.Commons.Tests.Crypto;

public sealed class ScrambledRsaKeyPairTests
{
    private const int PublicExponent = 65537;

    // A 128-byte modulus with its top bit set, as RSA-1024 moduli always have. The expected output is the reference's
    // ScrambledKeyPair applied to the same bytes.
    private const string ModulusHex =
        "8b30557a9fc4e90e33587da2c7ec11365b80a5caef14395e83a8cdf2173c6186abd0f51a3f6489aed3f81d42678cb1d6fb20456a8fb4d9fe23486d92b7dc01264b7095badf04294e7398bde2072c51769bc0e50a2f54799ec3e80d32577ca1c6eb10355a7fa4c9ee13385d82a7ccf1163b6085aacff4193e6388add2f71c4166";

    private const string ScrambledHex =
        "6721e32140c0c04040c0c040c02761a3e14040c0c04040c04040c0c04040c04040c0c04040c04040c0c040c0c04040c0c040c0c04040c0c040c0c04040c040402c51769b9fc4e90e33587da2c7ac51f69b80a5caef14395e83a8cdf2173c6186abd0f51a3f6489aed3f81d42678cb1d6fb20456a8fb4d9fe23486d92b7dc0126";

    [Fact]
    public void Scramble_matches_the_reference()
    {
        ScrambledRsaKeyPair.Scramble(Hex.Parse(ModulusHex)).Should().Equal(Hex.Parse(ScrambledHex));
    }

    [Fact]
    public void Unscramble_inverts_scramble_for_arbitrary_moduli()
    {
        var random = new Random(7);
        for (var round = 0; round < 200; round++)
        {
            var modulus = new byte[ScrambledRsaKeyPair.ModulusLength];
            random.NextBytes(modulus);

            var restored = ScrambledRsaKeyPair.Unscramble(ScrambledRsaKeyPair.Scramble(modulus));

            restored.Should().Equal(modulus, $"round {round} must restore the original modulus");
        }
    }

    [Fact]
    public void Unscramble_of_the_reference_output_gives_back_the_modulus()
    {
        ScrambledRsaKeyPair.Unscramble(Hex.Parse(ScrambledHex)).Should().Equal(Hex.Parse(ModulusHex));
    }

    [Fact]
    public void Generated_pair_exposes_a_scrambled_modulus_that_unscrambles_to_the_public_key()
    {
        using var pair = ScrambledRsaKeyPair.Generate();

        var modulus = ScrambledRsaKeyPair.Unscramble(pair.ScrambledModulus);

        pair.ScrambledModulus.Should().HaveCount(ScrambledRsaKeyPair.ModulusLength);
        modulus[0].Should().BeGreaterThanOrEqualTo((byte)0x80, "an RSA-1024 modulus has its top bit set");
    }

    [Fact]
    public void Decrypt_no_padding_recovers_a_message_encrypted_with_the_public_key()
    {
        using var pair = ScrambledRsaKeyPair.Generate();
        var modulus = ToBigInteger(ScrambledRsaKeyPair.Unscramble(pair.ScrambledModulus));
        var message = new byte[ScrambledRsaKeyPair.ModulusLength];
        new Random(11).NextBytes(message);
        message[0] = 0;

        var cipher = BigInteger.ModPow(ToBigInteger(message), PublicExponent, modulus);

        pair.DecryptNoPadding(ToFixed(cipher)).Should().Equal(message, "the output keeps its leading zero byte");
    }

    [Fact]
    public void Decrypt_rejects_a_block_that_is_not_smaller_than_the_modulus()
    {
        using var pair = ScrambledRsaKeyPair.Generate();
        var block = Enumerable.Repeat((byte)0xff, ScrambledRsaKeyPair.ModulusLength).ToArray();

        var decrypt = () => pair.DecryptNoPadding(block);

        decrypt.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Decrypt_rejects_a_block_of_the_wrong_length()
    {
        using var pair = ScrambledRsaKeyPair.Generate();

        var decrypt = () => pair.DecryptNoPadding(new byte[127]);

        decrypt.Should().Throw<ArgumentException>();
    }

    private static BigInteger ToBigInteger(ReadOnlySpan<byte> bigEndian) => new(bigEndian, isUnsigned: true, isBigEndian: true);

    private static byte[] ToFixed(BigInteger value)
    {
        var bytes = value.ToByteArray(isUnsigned: true, isBigEndian: true);
        var result = new byte[ScrambledRsaKeyPair.ModulusLength];
        bytes.CopyTo(result.AsSpan(ScrambledRsaKeyPair.ModulusLength - bytes.Length));
        return result;
    }
}
