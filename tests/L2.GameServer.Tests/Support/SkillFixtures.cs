using System.Globalization;
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;

namespace L2.GameServer.Tests.Support;

/// <summary>
/// Skill levels and effects for the tests, built the way the datapack's skill document builds them: a set of values, and the effects of each scope.
/// The effects are recorded instead of acting, so a test reads what the effect list did to them.
/// </summary>
internal static class SkillFixtures
{
    private static readonly IReadOnlyDictionary<EffectScope, IReadOnlyList<EffectTemplate>> NoEffects =
        new Dictionary<EffectScope, IReadOnlyList<EffectTemplate>>();

    /// <summary>The values of a level, by name.</summary>
    public static Dictionary<string, string> Values(params (string Name, string Value)[] pairs) => pairs.ToDictionary(pair => pair.Name, pair => pair.Value);

    /// <summary>A skill level with the given values. Its operate type is A1 (an instant skill) unless the values say otherwise.</summary>
    public static SkillTemplate Level(int id, int level = 1, IReadOnlyDictionary<string, string>? values = null,
        IReadOnlyDictionary<EffectScope, IReadOnlyList<EffectTemplate>>? effects = null, IReadOnlyList<ConditionBlock>? conditions = null)
    {
        var set = new StatSet();
        set.Set("skill_id", id.ToString(CultureInfo.InvariantCulture));
        set.Set("level", level.ToString(CultureInfo.InvariantCulture));
        set.Set("operateType", "A1");
        foreach (var (name, value) in values ?? new Dictionary<string, string>())
        {
            set.Set(name, value);
        }

        var route = level >= 100 ? level / 100 : 0;
        return new SkillTemplate(id, $"Skill {id}", level, route, set, conditions ?? [], effects ?? NoEffects);
    }

    /// <summary>A datapack effect with the given name, ticks, and funcs.</summary>
    public static EffectTemplate Effect(string name, int ticks = 0, params FuncTemplate[] funcs)
    {
        var attributes = new StatSet();
        attributes.Set("name", name);
        if (ticks > 0)
        {
            attributes.Set("ticks", ticks.ToString(CultureInfo.InvariantCulture));
        }

        return new EffectTemplate(name, attributes, new StatSet(), funcs, null, null, null);
    }

    /// <summary>A stat function of the datapack, with the order it gives, or -1 for the operation's default.</summary>
    public static FuncTemplate Func(string operation, string stat, double value, int order = -1) => new(operation, stat, order, value, null, null);

    /// <summary>The effects of one scope.</summary>
    public static IReadOnlyDictionary<EffectScope, IReadOnlyList<EffectTemplate>> Scoped(EffectScope scope, params EffectTemplate[] effects) =>
        new Dictionary<EffectScope, IReadOnlyList<EffectTemplate>> { [scope] = effects };

    /// <summary>The skill of a level, with the settings and the effect factory the test gives it.</summary>
    public static Skill Make(SkillTemplate template, IEffectFactory? factory = null, SkillSettings? settings = null) =>
        new(template, settings ?? TestSkills.Default, factory ?? new RecordingEffects(new EffectRecorder()));

    /// <summary>
    /// A continuous buff of the skill, built as the skill's general effects are: each effect that can start is added to the buff. The chance of the
    /// skill is not rolled, so the buff is the same on every run.
    /// </summary>
    public static BuffInfo Buff(Skill skill, Creature caster, Creature target)
    {
        var info = new BuffInfo(caster, target, skill);
        skill.ApplyEffectScope(EffectScope.General, info, applyInstantEffects: false, addContinuousEffects: true);
        return info;
    }
}

/// <summary>What the recorded effects did, in order: each call of a hook, as a short text.</summary>
internal sealed class EffectRecorder
{
    /// <summary>The calls, in the order they happened.</summary>
    public List<string> Calls { get; } = [];

    /// <summary>What <see cref="RecordingEffect.OnActionTime"/> returns: true keeps a toggle going, false stops it.</summary>
    public bool ContinueForever { get; set; }
}

/// <summary>An effect that records its hooks. Its type, flags and instant-ness are the datapack's, from the catalogue.</summary>
internal sealed class RecordingEffect(EffectTemplate template, EffectRecorder recorder) : Effect(template)
{
    public override void OnStart(Creature effector, Creature effected, Skill skill) => recorder.Calls.Add($"start {Name} {skill.Id}");

    public override bool OnActionTime(Creature effector, Creature effected, Skill skill)
    {
        recorder.Calls.Add($"tick {Name} {skill.Id}");
        return recorder.ContinueForever;
    }

    public override void OnExit(Creature effector, Creature effected, Skill skill) => recorder.Calls.Add($"exit {Name} {skill.Id}");
}

/// <summary>The factory of the recording effects.</summary>
internal sealed class RecordingEffects(EffectRecorder recorder) : IEffectFactory
{
    public Effect Create(EffectTemplate effectTemplate) => new RecordingEffect(effectTemplate, recorder);
}
