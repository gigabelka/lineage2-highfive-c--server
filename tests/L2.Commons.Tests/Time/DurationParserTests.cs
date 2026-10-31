using FluentAssertions;
using L2.Commons.Time;
using Xunit;

namespace L2.Commons.Tests.Time;

public sealed class DurationParserTests
{
    [Theory]
    [InlineData("30sec", 30)]
    [InlineData("1secs", 1)]
    [InlineData("5min", 5 * 60)]
    [InlineData("2hour", 2 * 3600)]
    [InlineData("1day", 86_400)]
    [InlineData("1week", 7 * 86_400)]
    [InlineData("1month", 30 * 86_400)]
    [InlineData("1year", 365 * 86_400)]
    public void Parses_each_reference_unit(string text, long seconds)
    {
        DurationParser.TryParse(text, out var duration).Should().BeTrue();

        duration.Should().Be(TimeSpan.FromSeconds(seconds));
    }

    [Fact]
    public void Unit_is_case_insensitive()
    {
        DurationParser.TryParse("1MIN", out var duration).Should().BeTrue();

        duration.Should().Be(TimeSpan.FromMinutes(1));
    }

    [Theory]
    [InlineData("")]
    [InlineData("5")]
    [InlineData("min")]
    [InlineData("5 min")]
    [InlineData("5ms")]
    [InlineData("-5min")]
    [InlineData("1.5hour")]
    [InlineData("٥min")] // Arabic-Indic digit five: rejected, as the reference parser does.
    public void Rejects_text_the_reference_parser_rejects(string text)
    {
        DurationParser.TryParse(text, out _).Should().BeFalse();
    }

    [Fact]
    public void Rejects_values_that_overflow_a_timespan()
    {
        DurationParser.TryParse("9999999999999999years", out _).Should().BeFalse();
    }
}
