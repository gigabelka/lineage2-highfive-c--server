#nullable enable
namespace L2.GameServer.Data;

/// <summary>
/// The datapack tables the game half reads while it runs. Each table is loaded once at start-up from the trimmed datapack under
/// <c>{DatapackRoot}/data</c>. The loaders of the remaining tables come with the milestones that need them (see PLAN.md, M4).
/// </summary>
public sealed record GameData(ExperienceTable Experience, PlayerTemplates Templates)
{
    /// <summary>Loads the tables. A missing or malformed file raises an exception that names the file.</summary>
    public static GameData Load(string datapackRoot)
    {
        var data = Path.Combine(datapackRoot, "data");
        return new GameData(
            ExperienceTable.Load(Path.Combine(data, "stats", "players", "experience.xml")),
            PlayerTemplates.Load(Path.Combine(data, "stats", "players", "templates")));
    }
}
