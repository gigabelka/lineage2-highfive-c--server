#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/SkillData.java (the load of the skill files, the base ones and the custom ones, into one table keyed by skill and level) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;

namespace L2.GameServer.Data;

/// <summary>
/// Every level of every skill of the datapack, keyed by skill id and level. The reference keys its table by a hash of the two, and a custom level with
/// the same key replaces the base one. <see cref="Count"/> is the number of levels; <see cref="SkillCount"/> is the number of skill ids.
/// </summary>
public sealed class SkillRegistry
{
    private readonly IReadOnlyDictionary<(int Id, int Level), SkillTemplate> _levels;
    private readonly int _skillCount;

    private SkillRegistry(IReadOnlyDictionary<(int Id, int Level), SkillTemplate> levels, int skillCount)
    {
        _levels = levels;
        _skillCount = skillCount;
    }

    /// <summary>The number of levels, the base ones and the enchant ones.</summary>
    public int Count => _levels.Count;

    /// <summary>The number of distinct skill ids.</summary>
    public int SkillCount => _skillCount;

    /// <summary>The level of a skill, or null when the datapack has no such level.</summary>
    public SkillTemplate? Find(int id, int level) => _levels.GetValueOrDefault((id, level));

    /// <summary>Reads every skill file under <paramref name="skillsDirectory"/>, the base files and, when <paramref name="customSkills"/> is set, the custom ones.</summary>
    /// <exception cref="InvalidDataException">A skill file is malformed, or a level is defined twice.</exception>
    public static SkillRegistry Load(string skillsDirectory, IEnchantSkillGroups enchantGroups, bool customSkills)
    {
        IReadOnlyList<string> custom = customSkills ? DatapackFiles.Custom(skillsDirectory, recursive: false) : [];
        var levels = DatapackFiles.Overlay(
            DatapackFiles.Top(skillsDirectory),
            custom,
            file => new SkillDocument(file, enchantGroups).Read().SelectMany(definition => definition.Templates)
                .Select(template => new KeyValuePair<(int Id, int Level), SkillTemplate>((template.SkillId, template.Level), template)),
            "skill level");
        var skillCount = levels.Keys.Select(key => key.Id).Distinct().Count();
        return new SkillRegistry(levels, skillCount);
    }
}
