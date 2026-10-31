using FluentAssertions;
using L2.Commons.Ids;
using Xunit;

namespace L2.Commons.Tests.Ids;

public sealed class HexIdTests
{
    [Fact]
    public void The_reference_hexid_round_trips_through_its_minimal_bytes()
    {
        const string hex = "-2ad66b3f483c22be097019f55c8abdf0";

        HexId.ToHex(HexId.FromHex(hex)).Should().Be(hex);
    }

    [Theory]
    [InlineData("7f", new byte[] { 0x7f })]
    [InlineData("80", new byte[] { 0x00, 0x80 })]
    [InlineData("-80", new byte[] { 0x80 })]
    [InlineData("-ff", new byte[] { 0xff, 0x01 })]
    public void Bytes_are_the_minimal_two_complement_form(string hex, byte[] expected)
    {
        HexId.FromHex(hex).Should().Equal(expected);
    }

    [Fact]
    public void Two_spellings_of_one_identity_normalise_to_the_same_text()
    {
        HexId.Normalize("-00ff").Should().Be("-ff");
    }

    [Fact]
    public void Text_that_is_not_hexadecimal_is_refused()
    {
        var parse = () => HexId.FromHex("xyz");

        parse.Should().Throw<FormatException>();
    }
}
