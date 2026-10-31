using FluentAssertions;
using L2.GameServer.Data;
using Xunit;

namespace L2.GameServer.Tests.Data;

public sealed class ExperienceTableTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("l2-experience-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Each_level_needs_the_experience_of_its_row()
    {
        var table = Load("""
            <table maxLevel="3">
              <experience level="1" tolevel="0" />
              <experience level="2" tolevel="68" />
              <experience level="3" tolevel="363" />
            </table>
            """);

        table.MaxLevel.Should().Be(3);
        table.ExpForLevel(1).Should().Be(0);
        table.ExpForLevel(2).Should().Be(68);
        table.ExpForLevel(3).Should().Be(363);
    }

    [Fact]
    public void A_level_above_the_table_takes_the_value_of_the_last_row()
    {
        var table = Load("""
            <table maxLevel="2">
              <experience level="1" tolevel="0" />
              <experience level="2" tolevel="68" />
            </table>
            """);

        table.ExpForLevel(9).Should().Be(68, "the progress of a character past the table is computed against the last row");
    }

    [Fact]
    public void A_level_below_one_needs_no_experience()
    {
        var table = Load("""<table maxLevel="1"><experience level="1" tolevel="0" /></table>""");

        table.ExpForLevel(0).Should().Be(0);
    }

    [Fact]
    public void A_level_with_no_row_is_refused_when_max_level_names_it()
    {
        var act = () => Load("""
            <table maxLevel="3">
              <experience level="1" tolevel="0" />
              <experience level="2" tolevel="68" />
            </table>
            """);

        act.Should().Throw<InvalidDataException>().WithMessage("*level 3*");
    }

    [Fact]
    public void A_repeated_level_is_refused()
    {
        var act = () => Load("""
            <table maxLevel="2">
              <experience level="1" tolevel="0" />
              <experience level="1" tolevel="5" />
              <experience level="2" tolevel="68" />
            </table>
            """);

        act.Should().Throw<InvalidDataException>().WithMessage("*level 1*");
    }

    [Fact]
    public void A_table_with_rows_past_max_level_is_accepted_and_the_rows_are_kept()
    {
        var table = Load("""
            <table maxLevel="2">
              <experience level="1" tolevel="0" />
              <experience level="2" tolevel="68" />
              <experience level="3" tolevel="363" />
            </table>
            """);

        table.MaxLevel.Should().Be(2, "maxLevel is the highest level a character can reach");
        table.ExpForLevel(3).Should().Be(363, "rows past maxLevel are kept, because the selection screen reads the row after a character's level");
    }

    private ExperienceTable Load(string xml)
    {
        var path = Path.Combine(_directory, "experience.xml");
        File.WriteAllText(path, "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n" + xml);
        return ExperienceTable.Load(path);
    }
}
