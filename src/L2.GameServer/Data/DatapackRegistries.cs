#nullable enable
namespace L2.GameServer.Data;

/// <summary>
/// The registries of the datapack that M4b builds: the skills and their enchant groups, the NPC templates, the hennas, the pets, the armour sets, the
/// categories and the skill trees. Each one is read the first time it is asked for, so a test or a tool that needs one table does not pay for the
/// others. The items and the character tables are loaded by <see cref="GameData"/>.
/// </summary>
public sealed class DatapackRegistries
{
    private readonly Lazy<EnchantSkillGroups> _enchantSkillGroups;
    private readonly Lazy<SkillRegistry> _skills;
    private readonly Lazy<NpcTemplates> _npcs;
    private readonly Lazy<Hennas> _hennas;
    private readonly Lazy<PetTemplates> _pets;
    private readonly Lazy<ArmorSets> _armorSets;
    private readonly Lazy<CategoryData> _categories;
    private readonly Lazy<SkillTrees> _skillTrees;
    private readonly Lazy<ClassSkillTrees> _classSkillTrees;

    /// <param name="dataDirectory">The datapack's <c>data</c> directory.</param>
    /// <param name="customNpcs">Whether the custom NPC files replace the base ones (<c>CustomNpcData</c>).</param>
    /// <param name="customSkills">Whether the custom skill files replace the base ones (<c>CustomSkillsLoad</c>).</param>
    public DatapackRegistries(string dataDirectory, bool customNpcs = true, bool customSkills = true)
    {
        var stats = Path.Combine(dataDirectory, "stats");
        _enchantSkillGroups = new Lazy<EnchantSkillGroups>(() => EnchantSkillGroups.Load(Path.Combine(dataDirectory, "EnchantSkillGroups.xml")));
        _skills = new Lazy<SkillRegistry>(() => SkillRegistry.Load(Path.Combine(stats, "skills"), _enchantSkillGroups.Value, customSkills));
        _npcs = new Lazy<NpcTemplates>(() => NpcTemplates.Load(Path.Combine(stats, "npcs"), customNpcs));
        _hennas = new Lazy<Hennas>(() => Hennas.Load(Path.Combine(stats, "hennaList.xml")));
        _pets = new Lazy<PetTemplates>(() => PetTemplates.Load(Path.Combine(stats, "pets")));
        _armorSets = new Lazy<ArmorSets>(() => ArmorSets.Load(Path.Combine(stats, "armorsets")));
        _categories = new Lazy<CategoryData>(() => CategoryData.Load(Path.Combine(dataDirectory, "CategoryData.xml")));
        _skillTrees = new Lazy<SkillTrees>(() => SkillTrees.Load(Path.Combine(dataDirectory, "SkillLearn.xml")));
        _classSkillTrees = new Lazy<ClassSkillTrees>(() => ClassSkillTrees.Load(Path.Combine(stats, "players", "skillTrees")));
    }

    /// <summary>The enchant groups that the skill routes refer to.</summary>
    public EnchantSkillGroups EnchantSkillGroups => _enchantSkillGroups.Value;

    /// <summary>Every level of every skill.</summary>
    public SkillRegistry Skills => _skills.Value;

    /// <summary>The NPC templates.</summary>
    public NpcTemplates Npcs => _npcs.Value;

    /// <summary>The hennas.</summary>
    public Hennas Hennas => _hennas.Value;

    /// <summary>The pet templates.</summary>
    public PetTemplates Pets => _pets.Value;

    /// <summary>The armour sets.</summary>
    public ArmorSets ArmorSets => _armorSets.Value;

    /// <summary>The categories.</summary>
    public CategoryData Categories => _categories.Value;

    /// <summary>The trainers' skill trees.</summary>
    public SkillTrees SkillTrees => _skillTrees.Value;

    /// <summary>The class skill trees, of which the automatically learned skills are read.</summary>
    public ClassSkillTrees ClassSkillTrees => _classSkillTrees.Value;
}
