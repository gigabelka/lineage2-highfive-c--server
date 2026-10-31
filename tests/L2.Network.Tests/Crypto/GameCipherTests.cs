using FluentAssertions;
using L2.Network.Crypto;
using L2.Network.Tests.Support;
using Xunit;

namespace L2.Network.Tests.Crypto;

/// <remarks>
/// Vectors are from the reference <c>Encryption</c> class, run unchanged with key 1122334455667788 c8279301a16c3197 and the
/// plaintext <c>p[i] = (i * 13 + 5) &amp; 0xff</c> for twenty bytes.
/// </remarks>
public sealed class GameCipherTests
{
    private static readonly byte[] Key = Hex.Parse("1122334455667788c8279301a16c3197");

    private static readonly byte[] Plain = Enumerable.Range(0, 20).Select(i => (byte)(i * 13 + 5)).ToArray();

    [Fact]
    public void First_encrypt_call_switches_the_cipher_on_and_leaves_the_bytes_alone()
    {
        var cipher = new GameCipher(Key);
        var packet = Hex.Parse("55");

        cipher.Encrypt(packet);

        Hex.Format(packet).Should().Be("55", "the key packet goes out in clear");
    }

    [Fact]
    public void Consecutive_packets_after_the_first_match_the_reference()
    {
        // The counter in the key moves by the packet length, so the three packets are one stream, not three fresh ciphers.
        var cipher = new GameCipher(Key);
        cipher.Encrypt(Hex.Parse("55"));

        var second = Plain.ToArray();
        var third = Plain.ToArray();
        var fourth = Plain.ToArray();
        cipher.Encrypt(second);
        cipher.Encrypt(third);
        cipher.Encrypt(fourth);

        Hex.Format(second).Should().Be("142408600c2c08e045180c99995bd18e4a8a56ee");
        Hex.Format(third).Should().Be("142408600c2c08e0510c188d8d4fc59a5e9e42fa");
        Hex.Format(fourth).Should().Be("142408600c2c08e07d2034a1a163e9b672b26ed6");
    }

    [Fact]
    public void Each_packet_advances_the_counter_so_a_repeated_payload_encrypts_differently()
    {
        var cipher = new GameCipher(Key);
        cipher.Encrypt(Hex.Parse("55"));

        var first = Plain.ToArray();
        var second = Plain.ToArray();
        cipher.Encrypt(first);
        cipher.Encrypt(second);

        first.Should().NotEqual(second, "the rolling key changes after every packet");
    }

    [Fact]
    public void Decryptor_enabled_the_way_the_client_is_recovers_every_packet_in_order()
    {
        var encryptor = new GameCipher(Key);
        var decryptor = new GameCipher(Key);
        encryptor.Encrypt(Hex.Parse("55"));
        decryptor.Encrypt(Hex.Parse("55"));

        for (var round = 0; round < 3; round++)
        {
            var sent = Plain.ToArray();
            encryptor.Encrypt(sent);

            decryptor.Decrypt(sent).Should().BeTrue();
            sent.Should().Equal(Plain, $"round {round} must decrypt to the original payload");
        }
    }

    [Fact]
    public void Decrypt_does_nothing_until_the_cipher_is_switched_on()
    {
        var cipher = new GameCipher(Key);
        var packet = Plain.ToArray();

        cipher.Decrypt(packet).Should().BeTrue();
        packet.Should().Equal(Plain);
    }

    [Fact]
    public void Encrypted_size_is_the_payload_size()
    {
        new GameCipher(Key).EncryptedSize(37).Should().Be(37);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(17)]
    public void Key_must_be_sixteen_bytes(int length)
    {
        var create = () => new GameCipher(new byte[length]);

        create.Should().Throw<ArgumentException>();
    }
}
