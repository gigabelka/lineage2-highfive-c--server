#nullable enable
using L2.GameServer.Items;

namespace L2.GameServer.Data;

/// <summary>
/// The datapack tables the game half reads while it runs. Each table is loaded once at start-up from the trimmed datapack under
/// <c>{DatapackRoot}/data</c>. The level-up table, the attribute bonuses, the item templates and the starting equipment are read here; the registries
/// of M4b (skills, NPCs, hennas, pets, armour sets, categories, skill trees, enchant groups) are read on first use through <see cref="Registries"/>.
/// </summary>
public sealed record GameData(
    ExperienceTable Experience,
    PlayerTemplates Templates,
    PlayerLevelUps LevelUps,
    BaseStatBonus StatBonus,
    HitConditionBonus HitConditions,
    ItemTemplates Items,
    InitialEquipment InitialEquipment,
    EnchantHpBonuses EnchantHpBonuses,
    EnchantItemData EnchantItems,
    EnchantItemGroups EnchantGroups,
    ElementalAttributeData Elementals,
    DatapackRegistries Registries)
{
    /// <summary>Loads the tables. A missing or malformed file raises an exception that names the file.</summary>
    /// <param name="datapackRoot">The datapack root, which holds <c>data/</c>.</param>
    /// <param name="options">The custom-file switches of <c>General.ini</c>. The shipped values when none are given.</param>
    public static GameData Load(string datapackRoot, DatapackOptions? options = null)
    {
        options ??= DatapackOptions.Shipped;
        var data = Path.Combine(datapackRoot, "data");
        var players = Path.Combine(data, "stats", "players");
        var templates = Path.Combine(players, "templates");
        var items = new ItemTemplates(Path.Combine(data, "stats", "items"), options.CustomItems);
        return new GameData(
            ExperienceTable.Load(Path.Combine(players, "experience.xml")),
            PlayerTemplates.Load(templates),
            PlayerLevelUps.Load(templates),
            BaseStatBonus.Load(Path.Combine(data, "stats", "statBonus.xml")),
            HitConditionBonus.Load(Path.Combine(data, "stats", "hitConditionBonus.xml")),
            items,
            InitialEquipment.Load(Path.Combine(players, "initialEquipment.xml")),
            EnchantHpBonuses.Load(Path.Combine(data, "stats", "enchantHPBonus.xml")),
            EnchantItemData.Load(Path.Combine(data, "EnchantItemData.xml"), items),
            EnchantItemGroups.Load(Path.Combine(data, "EnchantItemGroups.xml")),
            ElementalAttributeData.Load(Path.Combine(data, "ElementalAttributeData.xml"), items),
            new DatapackRegistries(data, options.CustomNpcs, options.CustomSkills));
    }
}
