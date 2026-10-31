using System.Globalization;
using System.Text;

namespace L2.Integration.Tests.GameServer.Support;

/// <summary>
/// A small datapack in a temporary directory: the experience table, the attribute bonuses and the nine starting templates, in the trimmed datapack's layout. The Dark
/// Fighter has the reference's attributes; the other classes share one set. The directory is written once per test run.
/// </summary>
internal static class DatapackFixture
{
    public static readonly int[] StartingClassIds = [0, 10, 18, 25, 31, 38, 44, 49, 53];

    private static readonly Lazy<string> RootDirectory = new(Write);

    /// <summary>The directory that holds <c>data/</c>, the value of <c>DatapackRoot</c>.</summary>
    public static string Root => RootDirectory.Value;

    /// <summary>
    /// The level-one gains of every template: 100 HP, 50 MP and 60 CP. The bonus of an attribute value <c>v</c> is <c>1 + v / 64</c>, which is exact in
    /// binary, so the maximum values of a test are whole numbers: a Fighter (CON 33, MEN 30) has 151 HP, 73 MP and 90 CP.
    /// </summary>
    private static string Write()
    {
        var root = Directory.CreateTempSubdirectory("l2-datapack-").FullName;
        var players = Path.Combine(root, "data", "stats", "players");
        var starting = Path.Combine(players, "templates", "StartingClass");
        Directory.CreateDirectory(starting);
        File.WriteAllText(Path.Combine(players, "experience.xml"), ExperienceXml);
        File.WriteAllText(Path.Combine(root, "data", "stats", "statBonus.xml"), StatBonusXml());
        foreach (var classId in StartingClassIds)
        {
            var (str, dex, con, intelligence, wit, men) = classId == 31 ? (41, 34, 32, 25, 12, 26) : (40, 30, 33, 21, 11, 30);
            File.WriteAllText(Path.Combine(starting, $"Class{classId}.xml"), Template(classId, str, dex, con, intelligence, wit, men));
        }

        return root;
    }

    private static string StatBonusXml()
    {
        var blocks = new StringBuilder();
        foreach (var block in new[] { "STR", "INT", "DEX", "WIT", "CON", "MEN" })
        {
            blocks.AppendFormat(CultureInfo.InvariantCulture, "  <{0}>\n", block);
            for (var value = 0; value < 100; value++)
            {
                var bonus = (1 + value / 64.0).ToString("R", CultureInfo.InvariantCulture);
                blocks.AppendFormat(CultureInfo.InvariantCulture, "    <stat value=\"{0}\" bonus=\"{1}\" />\n", value, bonus);
            }

            blocks.AppendFormat(CultureInfo.InvariantCulture, "  </{0}>\n", block);
        }

        return $"<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<list>\n{blocks}</list>\n";
    }

    private const string ExperienceXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <table maxLevel="3">
          <experience level="1" tolevel="0" />
          <experience level="2" tolevel="68" />
          <experience level="3" tolevel="363" />
          <experience level="4" tolevel="1168" />
        </table>
        """;

    private static string Template(int classId, int str, int dex, int con, int intelligence, int wit, int men) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <list>
          <classId>{classId}</classId>
          <staticData>
            <baseINT>{intelligence}</baseINT>
            <baseSTR>{str}</baseSTR>
            <baseCON>{con}</baseCON>
            <baseMEN>{men}</baseMEN>
            <baseDEX>{dex}</baseDEX>
            <baseWIT>{wit}</baseWIT>
          </staticData>
          <lvlUpgainData>
            <level val="1"><hp>100.0</hp><mp>50.0</mp><cp>60.0</cp></level>
            <level val="2"><hp>110.0</hp><mp>55.0</mp><cp>66.0</cp></level>
            <level val="3"><hp>120.0</hp><mp>60.0</mp><cp>72.0</cp></level>
          </lvlUpgainData>
        </list>
        """;
}
