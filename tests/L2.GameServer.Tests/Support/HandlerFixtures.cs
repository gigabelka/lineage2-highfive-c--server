using System.Globalization;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.GameServer.Stats;

namespace L2.GameServer.Tests.Support;

/// <summary>
/// Effects and skills built from datapack values, with the port's real handlers, for the handler and the cast tests. The values are the datapack's names, and
/// the effects are the datapack's effect names with their parameters, which the datapack writes as child elements.
/// </summary>
internal static class HandlerFixtures
{
    /// <summary>A datapack effect with the given name and ticks, and the given parameters.</summary>
    public static EffectTemplate Effect(string name, int ticks = 0, params (string Name, string Value)[] parameters)
    {
        var attributes = new StatSet();
        attributes.Set("name", name);
        if (ticks > 0)
        {
            attributes.Set("ticks", ticks.ToString(CultureInfo.InvariantCulture));
        }

        var values = new StatSet();
        foreach (var (key, value) in parameters)
        {
            values.Set(key, value);
        }

        return new EffectTemplate(name, attributes, values, [], null, null, null);
    }

    /// <summary>A datapack effect with the given name, its funcs, and no parameters.</summary>
    public static EffectTemplate EffectWithFuncs(string name, params FuncTemplate[] funcs)
    {
        var attributes = new StatSet();
        attributes.Set("name", name);
        return new EffectTemplate(name, attributes, new StatSet(), funcs, null, null, null);
    }

    /// <summary>
    /// A skill of one level, with the effects of each scope it is given and the values of the level. The effects are made by the port's own factory, so a
    /// stub effect fails when it is created.
    /// </summary>
    public static Skill Skill(int id, IReadOnlyDictionary<EffectScope, IReadOnlyList<EffectTemplate>> effects, params (string Name, string Value)[] values) =>
        SkillFixtures.Make(
            SkillFixtures.Level(id, 1, SkillFixtures.Values(values), effects),
            new DatapackEffectFactory());

    /// <summary>A skill of one level whose general effects are the given effects.</summary>
    public static Skill General(int id, params (string Name, string Value)[] values) =>
        Skill(id, new Dictionary<EffectScope, IReadOnlyList<EffectTemplate>>(), values);

    /// <summary>A skill of one level whose general effects are the given effects, in order.</summary>
    public static Skill WithGeneral(int id, IReadOnlyList<EffectTemplate> effects, params (string Name, string Value)[] values) =>
        Skill(id, new Dictionary<EffectScope, IReadOnlyList<EffectTemplate>> { [EffectScope.General] = effects }, values);
}
