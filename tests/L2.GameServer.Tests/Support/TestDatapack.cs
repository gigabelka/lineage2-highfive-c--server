using System.Globalization;
using System.Text;
using L2.GameServer.Data;

namespace L2.GameServer.Tests.Support;

/// <summary>
/// The tables character creation reads, in a temporary directory: the experience table, the attribute bonuses and three templates. Class 0 is a
/// Fighter (CON 33, MEN 30), class 1 a Warrior, which is a second class, and class 31 a Dark Fighter (CON 32, MEN 26). A level-one row gives 100 HP,
/// 50 MP and 60 CP, and the bonus of an attribute value <c>v</c> is <c>1 + v / 64</c>, so the expected maximums are whole numbers.
/// </summary>
internal static class TestDatapack
{
    private static readonly Lazy<GameData> Data = new(Load);

    /// <summary>The loaded tables. The directory is written once per test run.</summary>
    public static GameData Shared => Data.Value;

    private static GameData Load()
    {
        var root = Directory.CreateTempSubdirectory("l2-game-data-").FullName;
        var players = Path.Combine(root, "data", "stats", "players");
        var templates = Path.Combine(players, "templates");
        Directory.CreateDirectory(templates);
        File.WriteAllText(Path.Combine(players, "experience.xml"), ExperienceXml);
        File.WriteAllText(Path.Combine(root, "data", "stats", "statBonus.xml"), StatBonusXml());
        File.WriteAllText(Path.Combine(templates, "Fighter.xml"), Template(0, con: 33, men: 30));
        File.WriteAllText(Path.Combine(templates, "Warrior.xml"), Template(1, con: 33, men: 30));
        File.WriteAllText(Path.Combine(templates, "DarkFighter.xml"), Template(31, con: 32, men: 26));
        return GameData.Load(root);
    }

    private const string ExperienceXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <table maxLevel="2">
          <experience level="1" tolevel="0" />
          <experience level="2" tolevel="68" />
        </table>
        """;

    private static string Template(int classId, int con, int men) => $"""
        <?xml version="1.0" encoding="UTF-8"?>
        <list>
          <classId>{classId}</classId>
          <staticData>
            <baseINT>21</baseINT>
            <baseSTR>40</baseSTR>
            <baseCON>{con}</baseCON>
            <baseMEN>{men}</baseMEN>
            <baseDEX>30</baseDEX>
            <baseWIT>11</baseWIT>
          </staticData>
          <lvlUpgainData>
            <level val="1"><hp>100.0</hp><mp>50.0</mp><cp>60.0</cp></level>
            <level val="2"><hp>110.0</hp><mp>55.0</mp><cp>66.0</cp></level>
          </lvlUpgainData>
        </list>
        """;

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
}
