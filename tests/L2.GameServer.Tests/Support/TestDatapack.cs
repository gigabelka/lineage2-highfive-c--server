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
        File.WriteAllText(Path.Combine(root, "data", "stats", "hitConditionBonus.xml"), HitConditionXml);
        File.WriteAllText(Path.Combine(root, "data", "stats", "enchantHPBonus.xml"), EnchantHpBonusXml);
        File.WriteAllText(Path.Combine(root, "data", "EnchantItemData.xml"), EmptyListXml);
        File.WriteAllText(Path.Combine(root, "data", "EnchantItemGroups.xml"), EmptyListXml);
        File.WriteAllText(Path.Combine(root, "data", "ElementalAttributeData.xml"), EmptyListXml);
        File.WriteAllText(Path.Combine(root, "data", "stats", "hennaList.xml"), HennasXml);
        File.WriteAllText(Path.Combine(templates, "Fighter.xml"), Template(0, con: 33, men: 30));
        File.WriteAllText(Path.Combine(templates, "Warrior.xml"), Template(1, con: 33, men: 30));
        File.WriteAllText(Path.Combine(templates, "DarkFighter.xml"), Template(31, con: 32, men: 26));
        WriteItems(Path.Combine(root, "data", "stats", "items"));
        File.WriteAllText(Path.Combine(players, "initialEquipment.xml"), InitialEquipmentXml);
        var skillTrees = Path.Combine(players, "skillTrees");
        Directory.CreateDirectory(skillTrees);
        File.WriteAllText(Path.Combine(skillTrees, "Fighter.xml"), """
            <?xml version="1.0" encoding="UTF-8"?>
            <list>
              <skillTree type="classSkillTree" classId="0">
                <skill skillName="Automatic" skillId="9000" skillLevel="1" getLevel="1" autoGet="true" />
                <skill skillName="Automatic Ten" skillId="9000" skillLevel="10" getLevel="10" autoGet="true" />
                <skill skillName="Trainer" skillId="9001" skillLevel="1" getLevel="1" learnedByNpc="true" />
              </skillTree>
            </list>
            """);
        File.WriteAllText(Path.Combine(root, "data", "CategoryData.xml"), CategoryDataXml);
        Directory.CreateDirectory(Path.Combine(root, "data", "stats", "armorsets"));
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
            ("10", "Weapon", "Dagger", "rhand"),
            ("57", "EtcItem", "Adena", "none")));
        File.WriteAllText(Path.Combine(directory, "04400-04499.xml"), ItemFile(("4445", "EtcItem", "Dye", "none")));
        File.WriteAllText(Path.Combine(directory, "01100-01199.xml"), ItemFile(
            ("1146", "Armor", "Squire's Shirt", "chest"),
            ("1147", "Armor", "Squire's Pants", "legs")));
        File.WriteAllText(Path.Combine(directory, "02300-02399.xml"), ItemFile(
            ("2369", "Weapon", "Squire's Sword", "rhand")));
        File.WriteAllText(Path.Combine(directory, "05500-05599.xml"), ItemFile(
            ("5588", "EtcItem", "Tutorial Guide", "none")));

        // An item with a reuse delay and a shared group, for the item reuse of M9b.
        File.WriteAllText(Path.Combine(directory, "04300-04399.xml"), """
            <?xml version="1.0" encoding="UTF-8"?>
            <list>
              <item id="4393" type="EtcItem" name="Calculator">
                <set name="bodypart" val="none" />
                <set name="handler" val="Calculator" />
                <set name="reuse_delay" val="1500" />
                <set name="shared_reuse_group" val="7" />
              </item>
            </list>
            """);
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

    /// <summary>The class groups: class 0 is the base Fighter, class 1 the Warrior it becomes, and 31 the Dark Fighter of another race.</summary>
    private const string CategoryDataXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <list>
          <category name="FIRST_CLASS_GROUP"><id>0</id><id>10</id><id>31</id></category>
          <category name="SECOND_CLASS_GROUP"><id>1</id><id>11</id><id>32</id></category>
          <category name="THIRD_CLASS_GROUP"><id>2</id></category>
          <category name="FOURTH_CLASS_GROUP"><id>88</id></category>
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
            <basePAtk>4</basePAtk>
            <baseMAtk>6</baseMAtk>
            <basePDef><chest>31</chest><legs>18</legs><head>12</head><feet>7</feet><gloves>8</gloves><underwear>3</underwear><cloak>1</cloak></basePDef>
            <baseMDef><rear>9</rear><lear>9</lear><rfinger>5</rfinger><lfinger>5</lfinger><neck>13</neck></baseMDef>
            <baseCritRate>4</baseCritRate>
            <basePAtkSpd>300</basePAtkSpd>
            <baseAtkRange>40</baseAtkRange>
            <baseRndDam>10</baseRndDam>
            <baseAtkType>SWORD</baseAtkType>
          </staticData>
          <lvlUpgainData>
        {LevelRows()}
          </lvlUpgainData>
        </list>
        """;

    /// <summary>The rows of every level from 1 to 80, so that a test may raise a character to a level a class master gate asks for.</summary>
    private static string LevelRows() => string.Concat(Enumerable.Range(1, 80).Select(level => level switch
    {
        1 => """<level val="1"><hp>100.0</hp><mp>50.0</mp><cp>60.0</cp><hpRegen>2.0</hpRegen><mpRegen>1.0</mpRegen><cpRegen>2.0</cpRegen></level>""",
        2 => """<level val="2"><hp>110.0</hp><mp>55.0</mp><cp>66.0</cp><hpRegen>2.5</hpRegen><mpRegen>1.5</mpRegen><cpRegen>2.5</cpRegen></level>""",
        _ => $"""<level val="{level}"><hp>{100.0 + level}</hp><mp>{50.0 + level}</mp><cp>{60.0 + level}</cp></level>""",
    }));

    /// <summary>The place bonuses of the reference's file, which the formulas tests check against.</summary>
    private const string HitConditionXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <hitConditionBonus>
          <back val="10" />
          <dark val="-10" />
          <front val="0" />
          <high val="3" />
          <low val="-3" />
          <rain val="-3" />
          <side val="5" />
        </hitConditionBonus>
        """;

    /// <summary>An empty datapack list, for the enchant tables the tests do not use.</summary>
    private const string EmptyListXml = """<?xml version="1.0" encoding="UTF-8"?><list />""";

    /// <summary>
    /// The reference's first henna, which a level-one profession may draw: it gives one strength and takes three constitution. The dye is item 4445.
    /// </summary>
    private const string HennasXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <list>
          <henna dyeId="1" dyeName="dye_s1c3_d" dyeItemId="4445" dyeLevel="28">
            <stats str="1" con="-3" dex="0" int="0" men="0" wit="0" />
            <wear count="10" fee="37000" />
            <cancel count="5" fee="7400" />
            <classId>1</classId>
          </henna>
        </list>
        """;

    /// <summary>A small enchant HP table: a D-grade row with the reference's first levels, and a row without a grade.</summary>
    private const string EnchantHpBonusXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <list>
          <enchantHP grade="NONE"><bonus>0</bonus><bonus>0</bonus><bonus>0</bonus><bonus>4</bonus></enchantHP>
          <enchantHP grade="D"><bonus>0</bonus><bonus>0</bonus><bonus>0</bonus><bonus>9</bonus><bonus>26</bonus></enchantHP>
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
