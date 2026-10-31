namespace L2.Integration.Tests.GameServer.Support;

/// <summary>
/// A small datapack in a temporary directory: the experience table and the nine starting templates, in the trimmed datapack's layout. The Dark
/// Fighter has the reference's attributes; the other classes share one set. The directory is written once per test run.
/// </summary>
internal static class DatapackFixture
{
    public static readonly int[] StartingClassIds = [0, 10, 18, 25, 31, 38, 44, 49, 53];

    private static readonly Lazy<string> RootDirectory = new(Write);

    /// <summary>The directory that holds <c>data/</c>, the value of <c>DatapackRoot</c>.</summary>
    public static string Root => RootDirectory.Value;

    private static string Write()
    {
        var root = Directory.CreateTempSubdirectory("l2-datapack-").FullName;
        var players = Path.Combine(root, "data", "stats", "players");
        var starting = Path.Combine(players, "templates", "StartingClass");
        Directory.CreateDirectory(starting);
        File.WriteAllText(Path.Combine(players, "experience.xml"), ExperienceXml);
        foreach (var classId in StartingClassIds)
        {
            var (str, dex, con, intelligence, wit, men) = classId == 31 ? (41, 34, 32, 25, 12, 26) : (40, 30, 33, 21, 11, 30);
            File.WriteAllText(Path.Combine(starting, $"Class{classId}.xml"), Template(classId, str, dex, con, intelligence, wit, men));
        }

        return root;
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
        </list>
        """;
}
