#nullable enable
using System.Collections.Concurrent;
using L2.GameServer.Documents;
using L2.GameServer.Effects;

namespace L2.GameServer.Skills;

/// <summary>
/// The skills the engine names by their id and level, such as the skill a trigger casts. A level is built from its datapack template the first time it is
/// asked for, and the built skill is kept, so every caller shares one skill. The reference keeps every level of the datapack in a map at start-up; the port
/// builds the levels that are asked for, because the datapack holds 65,965 of them and a run uses a few.
/// </summary>
public sealed class SkillTable
{
    private readonly Func<int, int, SkillTemplate?> _templates;
    private readonly SkillSettings _settings;
    private readonly IEffectFactory _effects;
    private readonly Func<int, bool>? _isEnchantable;
    private readonly ConcurrentDictionary<int, Skill> _built = new();

    /// <param name="templates">The datapack level of an id and a level, or null when the datapack has no such level.</param>
    /// <param name="settings">The duration and reuse overrides, and the abnormal state rates, that every skill is built with.</param>
    /// <param name="effects">Creates the effects of the skills when they are first applied.</param>
    /// <param name="isEnchantable">
    /// Whether a skill has an enchant route, which the client's skill list shows. Null when the table is not backed by the datapack, and no skill is
    /// enchantable then.
    /// </param>
    public SkillTable(
        Func<int, int, SkillTemplate?> templates,
        SkillSettings settings,
        IEffectFactory effects,
        Func<int, bool>? isEnchantable = null)
    {
        _templates = templates;
        _settings = settings;
        _effects = effects;
        _isEnchantable = isEnchantable;
    }

    /// <summary>Whether the skill has an enchant route, as the client's skill list shows it.</summary>
    public bool IsEnchantable(int skillId) => _isEnchantable?.Invoke(skillId) ?? false;

    /// <summary>The skill of the id and the level, or null when the datapack has no such level.</summary>
    /// <exception cref="System.IO.InvalidDataException">The datapack level does not match the skill model. See <see cref="Skill"/>.</exception>
    public Skill? Find(int id, int level)
    {
        var key = Skill.SkillKey(id, level);
        if (_built.TryGetValue(key, out var built))
        {
            return built;
        }

        var template = _templates(id, level);
        if (template is null)
        {
            return null;
        }

        return _built.GetOrAdd(key, _ => new Skill(template, _settings, _effects));
    }
}
