using FluentAssertions;
using L2.LoginServer.Accounts;
using Xunit;

namespace L2.LoginServer.Tests.Accounts;

public sealed class AddressRulesTests
{
    [Fact]
    public void Without_rules_every_address_may_log_in()
    {
        new AddressRules([], []).Permits("10.0.0.1").Should().BeTrue();
    }

    [Fact]
    public void A_non_empty_allow_list_admits_only_its_addresses()
    {
        var rules = new AddressRules(["10.0.0.1"], []);

        rules.Permits("10.0.0.1").Should().BeTrue();
        rules.Permits("10.0.0.2").Should().BeFalse();
    }

    [Fact]
    public void The_deny_list_refuses_even_an_allowed_address()
    {
        var rules = new AddressRules(["10.0.0.1"], ["10.0.0.1"]);

        rules.Permits("10.0.0.1").Should().BeFalse();
    }
}
