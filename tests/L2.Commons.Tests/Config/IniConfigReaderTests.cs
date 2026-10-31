using FluentAssertions;
using L2.Commons.Config;
using L2.Commons.Tests.Support;
using Microsoft.Extensions.Logging;
using Xunit;

namespace L2.Commons.Tests.Config;

public sealed class IniConfigReaderTests
{
    [Fact]
    public void Trims_keys_and_values_and_skips_comments_and_blank_lines()
    {
        var reader = IniConfigReader.Parse("""
            # hash comment
            ! bang comment

              Name  =   value with spaces
            """);

        reader.GetString("Name", "default").Should().Be("value with spaces");
    }

    [Fact]
    public void Splits_on_the_first_equals_sign_only()
    {
        var reader = IniConfigReader.Parse("Expression = a=b=c");

        reader.GetString("Expression", string.Empty).Should().Be("a=b=c");
    }

    [Fact]
    public void Keeps_windows_paths_unchanged()
    {
        var reader = IniConfigReader.Parse(@"MySqlBinLocation = C:\xampp\mysql\bin\");

        reader.GetString("MySqlBinLocation", string.Empty).Should().Be(@"C:\xampp\mysql\bin\");
    }

    [Fact]
    public void Empty_value_is_a_present_empty_string_not_a_missing_key()
    {
        var reader = IniConfigReader.Parse("Password =");

        reader.Contains("Password").Should().BeTrue();
        reader.GetString("Password", "fallback").Should().BeEmpty();
    }

    [Fact]
    public void Joins_lines_that_end_with_a_backslash()
    {
        var reader = IniConfigReader.Parse("""
            Players = a,\
               b,\
               c
            """);

        reader.GetString("Players", string.Empty).Should().Be("a,b,c");
    }

    [Fact]
    public void Does_not_continue_a_comment_that_ends_with_a_backslash()
    {
        var reader = IniConfigReader.Parse("""
            # note that ends with a backslash \
            Key = 1
            """);

        reader.GetInt("Key", 0).Should().Be(1);
    }

    [Fact]
    public void Missing_key_returns_default_and_logs_only_at_debug()
    {
        var logger = new CapturingLogger<IniConfigReader>();
        var reader = IniConfigReader.Parse("Other = 1", logger: logger);

        reader.GetInt("Absent", 42).Should().Be(42);
        logger.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void Invalid_value_returns_default_and_logs_a_warning()
    {
        var logger = new CapturingLogger<IniConfigReader>();
        var reader = IniConfigReader.Parse("Port = abc", logger: logger);

        reader.GetInt("Port", 3306).Should().Be(3306);
        logger.Warnings.Should().ContainSingle().Which.Should().Contain("Port").And.Contain("abc");
    }

    [Fact]
    public void Boolean_that_does_not_parse_returns_default_not_false()
    {
        var reader = IniConfigReader.Parse("Enabled = maybe");

        reader.GetBool("Enabled", true).Should().BeTrue();
    }

    [Theory]
    [InlineData("True", true)]
    [InlineData("false", false)]
    [InlineData("TRUE", true)]
    public void Booleans_are_case_insensitive(string raw, bool expected)
    {
        var reader = IniConfigReader.Parse($"Flag = {raw}");

        reader.GetBool("Flag", !expected).Should().Be(expected);
    }

    [Fact]
    public void Section_value_overrides_global_value_for_the_active_section_only()
    {
        const string text = """
            Port = 9014

            [Login]
            DropPackets = False

            [Game]
            DropPackets = True
            """;

        IniConfigReader.Parse(text, section: "Game").GetBool("DropPackets", false).Should().BeTrue();
        IniConfigReader.Parse(text, section: "Login").GetBool("DropPackets", true).Should().BeFalse();
        IniConfigReader.Parse(text, section: "Game").GetInt("Port", 0).Should().Be(9014);
    }

    [Fact]
    public void Without_an_active_section_only_global_keys_are_visible()
    {
        const string text = """
            [Game]
            DropPackets = True
            """;

        IniConfigReader.Parse(text).GetBool("DropPackets", false).Should().BeFalse();
    }

    [Fact]
    public void Int_array_splits_on_the_literal_delimiter_and_trims_entries()
    {
        var reader = IniConfigReader.Parse("Ids = 1; 2 ;3");

        reader.GetIntArray("Ids", ";", []).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void Int_array_delimiter_is_not_a_regular_expression()
    {
        var reader = IniConfigReader.Parse("Ids = 1|2|3");

        reader.GetIntArray("Ids", "|", []).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void Empty_int_array_value_yields_an_empty_array()
    {
        var reader = IniConfigReader.Parse("Ids =");

        reader.GetIntArray("Ids", ";", [9]).Should().BeEmpty();
    }

    [Fact]
    public void Int_array_with_one_bad_entry_returns_the_default()
    {
        var logger = new CapturingLogger<IniConfigReader>();
        var reader = IniConfigReader.Parse("Ids = 1;x;3", logger: logger);

        reader.GetIntArray("Ids", ";", [7]).Should().Equal(7);
        logger.Warnings.Should().ContainSingle();
    }

    [Fact]
    public void Enum_is_matched_case_sensitively_like_java_valueOf()
    {
        var reader = IniConfigReader.Parse("Mode = On\nOther = on");

        reader.GetEnum("Mode", Mode.Off).Should().Be(Mode.On);
        reader.GetEnum("Other", Mode.Off).Should().Be(Mode.Off);
    }

    [Fact]
    public void Duration_uses_the_reference_unit_grammar()
    {
        var reader = IniConfigReader.Parse("Interval = 5min");

        reader.GetDuration("Interval", "1sec").Should().Be(TimeSpan.FromMinutes(5));
        reader.GetDuration("Absent", "2hour").Should().Be(TimeSpan.FromHours(2));
    }

    [Fact]
    public void Invalid_duration_default_is_a_programming_error()
    {
        var reader = IniConfigReader.Parse(string.Empty);

        var act = () => reader.GetDuration("Interval", "five minutes");

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Missing_file_is_a_warning_and_every_value_falls_back_to_its_default()
    {
        var logger = new CapturingLogger<IniConfigReader>();
        var reader = IniConfigReader.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".ini"), logger: logger);

        reader.GetInt("Port", 7).Should().Be(7);
        logger.Warnings.Should().ContainSingle();
    }

    [Fact]
    public void Load_reads_utf8_files_from_disk()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".ini");
        File.WriteAllText(path, "Greeting = привет\n");
        try
        {
            IniConfigReader.Load(path).GetString("Greeting", string.Empty).Should().Be("привет");
        }
        finally
        {
            File.Delete(path);
        }
    }

    private enum Mode
    {
        Off,
        On,
    }
}
