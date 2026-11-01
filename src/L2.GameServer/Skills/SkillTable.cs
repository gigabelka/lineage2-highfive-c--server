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
    private readonly ConcurrentDictionary<int, Skill> _built = new();

    /// <param name="templates">The datapack level of an id and a level, or null when the datapack has no such level.</param>
    /// <param name="settings">The duration and reuse overrides, and the abnormal state rates, that every skill is built with.</param>
    /// <param name="effects">Creates the effects of the skills when they are first applied.</param>
    public SkillTable(Func<int, int, SkillTemplate?> templates, SkillSettings settings, IEffectFactory effects)
    {
        _templates = templates;
        _settings = settings;
        _effects = effects;
    }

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
