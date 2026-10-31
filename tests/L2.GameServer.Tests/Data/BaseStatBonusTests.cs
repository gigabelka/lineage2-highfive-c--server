using System.Globalization;
using System.Text;
using FluentAssertions;
using L2.GameServer.Data;
using Xunit;

namespace L2.GameServer.Tests.Data;

public sealed class BaseStatBonusTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("l2-stat-bonus-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Each_value_gives_the_bonus_of_its_row_in_its_own_attribute()
    {
        var path = Write(Complete(bonus: value => (1 + value / 64.0).ToString("R", CultureInfo.InvariantCulture)));

        var table = BaseStatBonus.Load(path);

        table.Get(BaseStat.Constitution, 33).Should().Be(1 + 33 / 64.0);
        table.Get(BaseStat.Mentality, 0).Should().Be(1.0);
        table.Get(BaseStat.Mentality, 99).Should().Be(1 + 99 / 64.0);
    }

    [Fact]
    public void A_value_outside_the_table_is_an_argument_error_not_a_default()
    {
        var table = BaseStatBonus.Load(Write(Complete(bonus: _ => "1")));

        Action low = () => table.Get(BaseStat.Constitution, -1);
        Action high = () => table.Get(BaseStat.Constitution, BaseStatBonus.MaxStatValue);

        low.Should().Throw<ArgumentOutOfRangeException>();
        high.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void A_value_with_no_row_is_refused_at_load()
    {
        var path = Write(Complete(bonus: _ => "1", skip: 50));

        Action load = () => BaseStatBonus.Load(path);

        load.Should().Throw<InvalidDataException>().WithMessage("*has no row for value 50*");
    }

    [Fact]
    public void A_missing_attribute_block_is_refused_at_load()
    {
        var path = Write(Complete(bonus: _ => "1").Replace("<MEN>", "<XXX>").Replace("</MEN>", "</XXX>"));

        Action load = () => BaseStatBonus.Load(path);

        load.Should().Throw<InvalidDataException>().WithMessage("*has no MEN block*");
    }

    private string Write(string text)
    {
        var path = Path.Combine(_directory, "statBonus.xml");
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>All six blocks with the rows 0 to 99, except the value <paramref name="skip"/> in the first block when it is given.</summary>
    private static string Complete(Func<int, string> bonus, int? skip = null)
    {
        var text = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<list>\n");
        foreach (var block in new[] { "STR", "INT", "DEX", "WIT", "CON", "MEN" })
        {
            text.AppendFormat(CultureInfo.InvariantCulture, "  <{0}>\n", block);
            for (var value = 0; value < BaseStatBonus.MaxStatValue; value++)
            {
                if (block == "STR" && value == skip)
                {
                    continue;
                }

                text.AppendFormat(CultureInfo.InvariantCulture, "    <stat value=\"{0}\" bonus=\"{1}\" />\n", value, bonus(value));
            }

            text.AppendFormat(CultureInfo.InvariantCulture, "  </{0}>\n", block);
        }

        return text.Append("</list>\n").ToString();
    }
}
