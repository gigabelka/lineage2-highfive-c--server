using FluentAssertions;
using L2.Commons.Crypto;
using Xunit;

namespace L2.Commons.Tests.Crypto;

public sealed class RsaKeyPoolTests
{
    [Fact]
    public void The_pool_holds_the_requested_number_of_pairs_and_picks_a_usable_one()
    {
        using var pool = new RsaKeyPool(size: 3);

        var pair = pool.Pick();

        pool.Size.Should().Be(3);
        pair.Modulus.Should().HaveCount(ScrambledRsaKeyPair.ModulusLength);
    }

    [Fact]
    public void A_pool_needs_at_least_one_pair()
    {
        var create = () => new RsaKeyPool(size: 0);

        create.Should().Throw<ArgumentOutOfRangeException>();
    }
}
