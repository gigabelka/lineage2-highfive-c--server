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
        WriteItems(Path.Combine(root, "data", "stats", "items"));
        File.WriteAllText(Path.Combine(players, "initialEquipment.xml"), InitialEquipmentXml);
        return GameData.Load(root);
    }

    /// <summary>
    /// The items the starting equipment names, one file per range as the datapack names them. The Squire's Sword is the weapon of a class 0 character and
    /// the Dagger is carried, not worn. The Tutorial Guide is an etc item, which can never be worn.
    /// </summary>
    private static void WriteItems(string directory)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "00000-00099.xml"), ItemFile(
            ("10", "Weapon", "Dagger", "rhand")));
        File.WriteAllText(Path.Combine(directory, "01100-01199.xml"), ItemFile(
            ("1146", "Armor", "Squire's Shirt", "chest"),
            ("1147", "Armor", "Squire's Pants", "legs")));
        File.WriteAllText(Path.Combine(directory, "02300-02399.xml"), ItemFile(
            ("2369", "Weapon", "Squire's Sword", "rhand")));
        File.WriteAllText(Path.Combine(directory, "05500-05599.xml"), ItemFile(
            ("5588", "EtcItem", "Tutorial Guide", "none")));
    }

    private static string ItemFile(params (string Id, string Type, string Name, string BodyPart)[] items)
    {
        var body = string.Concat(items.Select(item => $"""
              <item id="{item.Id}" type="{item.Type}" name="{item.Name}">
                <set name="bodypart" val="{item.BodyPart}" />
              </item>

            """));
        return $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <list>
            {body}</list>
            """;
    }

    private const string InitialEquipmentXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <list>
          <equipment classId="0">
            <item id="2369" count="1" equipped="true" />
            <item id="10" count="1" />
            <item id="1146" count="1" equipped="true" />
            <item id="1147" count="1" equipped="true" />
            <item id="5588" count="1" />
          </equipment>
        </list>
        """;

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
            <baseMoveSpd><walk>85</walk><run>122</run><slowSwim>50</slowSwim><fastSwim>50</fastSwim></baseMoveSpd>
            <collisionMale><radius>7.5</radius><height>24</height></collisionMale>
            <collisionFemale><radius>7.0</radius><height>23.5</height></collisionFemale>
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
