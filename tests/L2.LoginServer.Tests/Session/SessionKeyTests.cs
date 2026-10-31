using FluentAssertions;
using L2.LoginServer.Session;
using Xunit;

namespace L2.LoginServer.Tests.Session;

public sealed class SessionKeyTests
{
    [Fact]
    public void The_play_pair_always_takes_part_in_the_comparison_and_the_login_pair_only_when_asked()
    {
        var issued = new SessionKey(1, 2, 3, 4);
        var presented = new SessionKey(9, 9, 3, 4);

        issued.Matches(presented, checkLoginPair: false).Should().BeTrue();
        issued.Matches(presented, checkLoginPair: true).Should().BeFalse();
    }

    [Fact]
    public void A_different_play_pair_never_matches()
    {
        var issued = new SessionKey(1, 2, 3, 4);

        issued.Matches(new SessionKey(1, 2, 3, 5), checkLoginPair: false).Should().BeFalse();
    }

    [Fact]
    public void Created_keys_carry_random_values_and_not_zeros()
    {
        var key = SessionKey.Create();

        new[] { key.LoginOk1, key.LoginOk2, key.PlayOk1, key.PlayOk2 }.Should().OnlyContain(value => value != 0, "a zero from a 32-bit random source is a one in four billion event");
    }
}
