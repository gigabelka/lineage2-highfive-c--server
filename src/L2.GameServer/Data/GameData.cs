#nullable enable
namespace L2.GameServer.Data;

/// <summary>
/// The datapack tables the game half reads while it runs. Each table is loaded once at start-up from the trimmed datapack under
/// <c>{DatapackRoot}/data</c>. The loaders of the remaining tables come with the milestones that need them (see PLAN.md, M4). The level-up
/// table and the attribute bonuses are the minimal loaders that character creation needs before M5 derives the stats in full.
/// </summary>
public sealed record GameData(ExperienceTable Experience, PlayerTemplates Templates, PlayerLevelUps LevelUps, BaseStatBonus StatBonus)
{
    /// <summary>Loads the tables. A missing or malformed file raises an exception that names the file.</summary>
    public static GameData Load(string datapackRoot)
    {
        var data = Path.Combine(datapackRoot, "data");
        var players = Path.Combine(data, "stats", "players");
        var templates = Path.Combine(players, "templates");
        return new GameData(
            ExperienceTable.Load(Path.Combine(players, "experience.xml")),
            PlayerTemplates.Load(templates),
            PlayerLevelUps.Load(templates),
            BaseStatBonus.Load(Path.Combine(data, "stats", "statBonus.xml")));
    }
}
