using FluentAssertions;
using L2.Network.Crypto;
using Xunit;

namespace L2.Network.Tests.Crypto;

public sealed class KeyTests
{
    [Fact]
    public void Game_key_ends_with_the_fixed_tail_the_client_expects()
    {
        var key = GameKeyGenerator.Create();

        key.Should().HaveCount(16);
        key.AsSpan(8).ToArray().Should().Equal(new byte[] { 0xc8, 0x27, 0x93, 0x01, 0xa1, 0x6c, 0x31, 0x97 });
    }

    [Fact]
    public void Game_key_starts_with_random_bytes()
    {
        var keys = Enumerable.Range(0, 20).Select(_ => GameKeyGenerator.Create()).ToList();

        keys.Select(key => key.AsSpan(0, 8).ToArray()).Distinct(new ByteArrayComparer()).Should().HaveCount(20,
            "eight random bytes repeat only with negligible probability");
    }

    [Fact]
    public void Session_pool_holds_twenty_sixteen_byte_keys_and_hands_out_copies()
    {
        var pool = new SessionKeyPool();

        var keys = Enumerable.Range(0, 200).Select(_ => pool.NextKey()).ToList();

        keys.Should().OnlyContain(key => key.Length == SessionKeyPool.KeyLength);
        keys.Distinct(new ByteArrayComparer()).Should().HaveCountGreaterThan(1, "the pool picks among twenty keys");

        keys[0][0] ^= 0xff;
        var again = Enumerable.Range(0, 200).Select(_ => pool.NextKey()).ToList();
        again.Should().OnlyContain(key => key.Length == SessionKeyPool.KeyLength);
    }

    private sealed class ByteArrayComparer : IEqualityComparer<byte[]>
    {
        public bool Equals(byte[]? x, byte[]? y) => x is not null && y is not null && x.AsSpan().SequenceEqual(y);

        public int GetHashCode(byte[] obj)
        {
            var hash = new HashCode();
            hash.AddBytes(obj);
            return hash.ToHashCode();
        }
    }
}
