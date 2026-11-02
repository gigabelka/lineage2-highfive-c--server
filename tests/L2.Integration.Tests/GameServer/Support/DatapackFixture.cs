using System.Globalization;
using System.Text;

namespace L2.Integration.Tests.GameServer.Support;

/// <summary>
/// A small datapack in a temporary directory: the experience table, the attribute bonuses, the nine starting templates, the items of the class 0 starting
/// equipment and that equipment, in the trimmed datapack's layout. The Dark
/// Fighter has the reference's attributes; the other classes share one set. The directory is written once per test run.
/// </summary>
internal static class DatapackFixture
{
    /// <summary>The classes the fixture has templates for: the nine starting classes and the Human Wizard, whose first profession may wear hennas.</summary>
    public static readonly int[] StartingClassIds = [0, 10, 11, 18, 25, 31, 38, 44, 49, 53];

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
        File.WriteAllText(Path.Combine(root, "data", "stats", "hitConditionBonus.xml"), HitConditionXml);
        File.WriteAllText(Path.Combine(root, "data", "stats", "enchantHPBonus.xml"), EnchantHpBonusXml);
        File.WriteAllText(Path.Combine(root, "data", "stats", "hennaList.xml"), HennasXml);
        File.WriteAllText(Path.Combine(root, "data", "CategoryData.xml"), """<?xml version="1.0" encoding="UTF-8"?><list />""");
        File.WriteAllText(Path.Combine(root, "data", "EnchantSkillGroups.xml"), """<?xml version="1.0" encoding="UTF-8"?><list />""");
        File.WriteAllText(Path.Combine(root, "data", "EnchantItemData.xml"), """<?xml version="1.0" encoding="UTF-8"?><list><enchant id="955" targetGrade="D" maxEnchant="16" /></list>""");
        File.WriteAllText(Path.Combine(root, "data", "EnchantItemGroups.xml"), """<?xml version="1.0" encoding="UTF-8"?><list><enchantRateGroup name="FIGHTER_WEAPON_GROUP"><current enchant="0-2" chance="100" /><current enchant="3-15" chance="66" /><current enchant="16-65535" chance="0" /></enchantRateGroup><enchantScrollGroup id="0"><enchantRate group="FIGHTER_WEAPON_GROUP"><item slot="rhand" magicWeapon="false" /><item slot="lrhand" magicWeapon="false" /></enchantRate></enchantScrollGroup></list>""");
        File.WriteAllText(Path.Combine(root, "data", "ElementalAttributeData.xml"), """<?xml version="1.0" encoding="UTF-8"?><list><item id="9546" elemental="FIRE" type="STONE" /></list>""");
        foreach (var classId in StartingClassIds)
        {
            var (str, dex, con, intelligence, wit, men) = classId == 31 ? (41, 34, 32, 25, 12, 26) : (40, 30, 33, 21, 11, 30);
            File.WriteAllText(Path.Combine(starting, $"Class{classId}.xml"), Template(classId, str, dex, con, intelligence, wit, men));
        }

        WriteItems(Path.Combine(root, "data", "stats", "items"));
        Directory.CreateDirectory(Path.Combine(root, "data", "zones"));
        Directory.CreateDirectory(Path.Combine(root, "data", "stats", "armorsets"));
        Directory.CreateDirectory(Path.Combine(root, "data", "stats", "npcs"));
        WriteSkills(Path.Combine(root, "data", "stats", "skills"));
        WriteSkillTrees(Path.Combine(players, "skillTrees"));
        File.WriteAllText(Path.Combine(players, "initialEquipment.xml"), InitialEquipmentXml);
        return root;
    }

    /// <summary>
    /// The items the class 0 equipment names, one file per range as the datapack names them: the Squire's Sword and the Squire's clothes are worn, the
    /// Dagger and the Tutorial Guide are carried, and the guide is an etc item that can never be worn.
    /// </summary>
    private static void WriteItems(string directory)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "00000-00099.xml"), ItemFile(("10", "Weapon", "Dagger", "rhand")));
        File.WriteAllText(Path.Combine(directory, "01100-01199.xml"), ItemFile(
            ("1146", "Armor", "Squire's Shirt", "chest"),
            ("1147", "Armor", "Squire's Pants", "legs")));
        File.WriteAllText(Path.Combine(directory, "02300-02399.xml"), ItemFile(("2369", "Weapon", "Squire's Sword", "rhand")));
        File.WriteAllText(Path.Combine(directory, "05500-05599.xml"), ItemFile(("5588", "EtcItem", "Tutorial Guide", "none")));

        // The items of the henna path: Adena and a dye.
        File.WriteAllText(Path.Combine(directory, "00057-04445.xml"), """
            <?xml version="1.0" encoding="UTF-8"?>
            <list>
              <item id="57" type="EtcItem" name="Adena">
                <set name="bodypart" val="none" />
                <set name="is_stackable" val="true" />
              </item>
              <item id="4445" type="EtcItem" name="Dye">
                <set name="bodypart" val="none" />
                <set name="is_stackable" val="true" />
              </item>
            </list>
            """);

        // The potion path of M9b: a healing potion whose skill heals, and the same potion restricted to the Kamael race, which the port never has.
        File.WriteAllText(Path.Combine(directory, "01060-01061.xml"), """
            <?xml version="1.0" encoding="UTF-8"?>
            <list>
              <item id="1060" type="EtcItem" name="Lesser Healing Potion">
                <set name="bodypart" val="none" />
                <set name="etcitem_type" val="POTION" />
                <set name="default_action" val="SKILL_REDUCE" />
                <set name="immediate_effect" val="true" />
                <set name="is_stackable" val="true" />
                <set name="handler" val="ItemSkills" />
                <skills>
                  <skill id="2031" level="1" />
                </skills>
              </item>
              <item id="1061" type="EtcItem" name="Kamael Potion">
                <set name="bodypart" val="none" />
                <set name="etcitem_type" val="POTION" />
                <set name="default_action" val="SKILL_REDUCE" />
                <set name="immediate_effect" val="true" />
                <set name="is_stackable" val="true" />
                <set name="handler" val="ItemSkills" />
                <conditions msgId="113">
                  <player races="KAMAEL" />
                </conditions>
                <skills>
                  <skill id="2031" level="1" />
                </skills>
              </item>
            </list>
            """);

        // The pair the enchant path of M9b needs: a D-grade sword the D scroll fits, and the scroll itself.
        File.WriteAllText(Path.Combine(directory, "00069-00955.xml"), """
            <?xml version="1.0" encoding="UTF-8"?>
            <list>
              <item id="69" type="Weapon" name="Bastard Sword">
                <set name="bodypart" val="rhand" />
                <set name="weapon_type" val="SWORD" />
                <set name="crystal_type" val="D" />
                <set name="enchant_enabled" val="true" />
                <set name="element_enabled" val="true" />
              </item>
              <item id="955" type="EtcItem" name="Scroll: Enchant Weapon (D-Grade)">
                <set name="bodypart" val="none" />
                <set name="etcitem_type" val="SCRL_ENCHANT_WP" />
                <set name="handler" val="EnchantScrolls" />
                <set name="is_stackable" val="true" />
              </item>
              <item id="9546" type="EtcItem" name="Fire Stone">
                <set name="bodypart" val="none" />
                <set name="handler" val="EnchantAttribute" />
                <set name="is_stackable" val="true" />
              </item>
            </list>
            """);

        // The calculator and dice paths of M9b: an item whose use opens the client's calculator, and a dice item.
        File.WriteAllText(Path.Combine(directory, "04232-04393.xml"), """
            <?xml version="1.0" encoding="UTF-8"?>
            <list>
              <item id="4232" type="EtcItem" name="Dice">
                <set name="bodypart" val="none" />
                <set name="default_action" val="DICE" />
                <set name="handler" val="RollingDice" />
              </item>
              <item id="4393" type="EtcItem" name="Calculator">
                <set name="bodypart" val="none" />
                <set name="default_action" val="CALC" />
                <set name="handler" val="Calculator" />
              </item>
              <item id="4394" type="EtcItem" name="Calculator With Reuse">
                <set name="bodypart" val="none" />
                <set name="default_action" val="CALC" />
                <set name="handler" val="Calculator" />
                <set name="reuse_delay" val="1500" />
                <set name="shared_reuse_group" val="7" />
              </item>
            </list>
            """);

        // The freight and attribute release paths of M9b: an S84 weapon whose release costs the reference's price, and a freightable scroll.
        File.WriteAllText(Path.Combine(directory, "00052-13016.xml"), """
            <?xml version="1.0" encoding="UTF-8"?>
            <list>
              <item id="52" type="Weapon" name="Vesper Dual Sword">
                <set name="bodypart" val="lrhand" />
                <set name="weapon_type" val="DUAL" />
                <set name="crystal_type" val="S84" />
                <set name="element_enabled" val="true" />
              </item>
              <item id="13016" type="EtcItem" name="My Teleport Scroll">
                <set name="bodypart" val="none" />
                <set name="is_freightable" val="true" />
                <set name="is_stackable" val="true" />
              </item>
            </list>
            """);
    }

    /// <summary>
    /// The skill of the potion the client's item path uses: a self heal of a known power. The datapack's file is written with no schema, so it is read
    /// unchecked, as every fixture file is.
    /// </summary>
    /// <summary>
    /// The class tree of the Fighter: one automatic passive skill and one the class tree gives only to a trainer. The automatic one is taught when a
    /// character enters the world; the trainer one is taught only when <c>AutoLearnSkills</c> is on, so a test can tell the two apart.
    /// </summary>
    private static void WriteSkillTrees(string directory)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "HumanFighter.xml"), """
            <?xml version="1.0" encoding="UTF-8"?>
            <list>
              <skillTree type="classSkillTree" classId="0">
                <skill skillName="Fixture Passive" skillId="9000" skillLevel="1" getLevel="1" autoGet="true" />
                <skill skillName="Fixture Trainer Skill" skillId="9001" skillLevel="1" getLevel="1" learnedByNpc="true" />
              </skillTree>
            </list>
            """);
    }

    private static void WriteSkills(string directory)
    {
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "09000-09099.xml"), """
            <?xml version="1.0" encoding="UTF-8"?>
            <list>
              <skill id="9000" levels="1" name="Fixture Passive">
                <operateType>P</operateType>
                <targetType>SELF</targetType>
                <isMagic>2</isMagic>
                <magicLevel>1</magicLevel>
              </skill>
              <skill id="9001" levels="1" name="Fixture Trainer Skill">
                <operateType>A1</operateType>
                <targetType>SELF</targetType>
                <isMagic>2</isMagic>
                <magicLevel>1</magicLevel>
              </skill>
            </list>
            """);
        File.WriteAllText(Path.Combine(directory, "02000-02099.xml"), """
            <?xml version="1.0" encoding="UTF-8"?>
            <list>
              <skill id="2031" levels="1" name="Lesser Healing Potion">
                <operateType>A2</operateType>
                <targetType>SELF</targetType>
                <isMagic>2</isMagic>
                <magicLevel>1</magicLevel>
                <reuseDelay>10000</reuseDelay>
                <effects>
                  <effect name="Heal">
                    <power>40</power>
                  </effect>
                </effects>
              </skill>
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

    /// <summary>The place bonuses of the reference's file, as the combat formulas read them.</summary>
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

    /// <summary>The reference's first henna, which the Human Wizard (class 11) may draw: one strength for three constitution.</summary>
    private const string HennasXml = """
        <?xml version="1.0" encoding="UTF-8"?>
        <list>
          <henna dyeId="1" dyeName="dye_s1c3_d" dyeItemId="4445" dyeLevel="28">
            <stats str="1" con="-3" dex="0" int="0" men="0" wit="0" />
            <wear count="10" fee="37000" />
            <cancel count="5" fee="7400" />
            <classId>11</classId>
          </henna>
        </list>
        """;

    /// <summary>The enchant HP table, with the reference's first D-grade levels.</summary>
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
            <baseMoveSpd><walk>85</walk><run>122</run><slowSwim>50</slowSwim><fastSwim>50</fastSwim></baseMoveSpd>
            <collisionMale><radius>7.5</radius><height>24</height></collisionMale>
            <collisionFemale><radius>7.0</radius><height>23.5</height></collisionFemale>
          </staticData>
          <lvlUpgainData>
            <level val="1"><hp>100.0</hp><mp>50.0</mp><cp>60.0</cp></level>
            <level val="2"><hp>110.0</hp><mp>55.0</mp><cp>66.0</cp></level>
            <level val="3"><hp>120.0</hp><mp>60.0</mp><cp>72.0</cp></level>
          </lvlUpgainData>
        </list>
        """;
}
