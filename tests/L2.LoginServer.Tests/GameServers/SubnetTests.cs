using System.Net;
using FluentAssertions;
using L2.LoginServer.GameServers;
using Xunit;

namespace L2.LoginServer.Tests.GameServers;

public sealed class SubnetTests
{
    [Fact]
    public void A_subnet_contains_the_addresses_inside_its_prefix()
    {
        var subnet = Subnet.Parse("192.168.0.0/16");

        subnet.Contains(IPAddress.Parse("192.168.44.7")).Should().BeTrue();
        subnet.Contains(IPAddress.Parse("192.169.0.1")).Should().BeFalse();
    }

    [Fact]
    public void The_zero_prefix_matches_every_ipv4_address()
    {
        Subnet.Parse("0.0.0.0/0").Contains(IPAddress.Parse("10.1.2.3")).Should().BeTrue();
    }

    [Fact]
    public void An_ipv4_mapped_address_is_matched_by_its_ipv4_subnet()
    {
        Subnet.Parse("127.0.0.0/8").Contains(IPAddress.Parse("::ffff:127.0.0.1")).Should().BeTrue();
    }

    [Fact]
    public void A_subnet_without_a_prefix_is_a_single_address()
    {
        var subnet = Subnet.Parse("10.0.0.5");

        subnet.Contains(IPAddress.Parse("10.0.0.5")).Should().BeTrue();
        subnet.Contains(IPAddress.Parse("10.0.0.6")).Should().BeFalse();
    }

    [Theory]
    [InlineData("::1")]
    [InlineData("10.0.0.0/33")]
    [InlineData("not-an-address")]
    public void Malformed_subnets_are_refused(string text)
    {
        var parse = () => Subnet.Parse(text);

        parse.Should().Throw<FormatException>();
    }
}
