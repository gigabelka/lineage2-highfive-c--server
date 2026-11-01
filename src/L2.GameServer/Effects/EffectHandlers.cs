#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/handler/EffectHandler.java (the handler map, and the creation of an effect with the handler its name picks) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;

namespace L2.GameServer.Effects;

/// <summary>
/// The effects that have a handler in the port, by the name the datapack gives them. Every other name of <see cref="EffectRegistry"/> is a stub: it resolves,
/// and the effect throws <see cref="NotSupportedException"/> when it is created. The counter of the stubs is the registry's count less this table's.
/// </summary>
public static class EffectHandlers
{
    private static readonly Dictionary<string, Func<EffectTemplate, Effect>> Factories = new(StringComparer.Ordinal)
    {
        ["Buff"] = template => new Buff(template),
        ["CpHeal"] = template => new CpHeal(template),
        ["Debuff"] = template => new Debuff(template),
        ["DamOverTime"] = template => new DamOverTime(template),
        ["DefenceTrait"] = template => new DefenceTrait(template),
        ["DispelBySlot"] = template => new DispelBySlot(template),
        ["FatalBlow"] = template => new FatalBlow(template),
        ["Heal"] = template => new Heal(template),
        ["HpByLevel"] = template => new HpByLevel(template),
        ["HpDrain"] = template => new HpDrain(template),
        ["MagicalDamage"] = template => new MagicalDamage(template),
        ["ManaHeal"] = template => new ManaHeal(template),
        ["ManaHealByLevel"] = template => new ManaHealByLevel(template),
        ["MpConsumePerLevel"] = template => new MpConsumePerLevel(template),
        ["PhysicalDamage"] = template => new PhysicalDamage(template),
        ["Resurrection"] = template => new Resurrection(template),
        ["Root"] = template => new Root(template),
        ["Sleep"] = template => new Sleep(template),
        ["Stun"] = template => new Stun(template),
    };

    /// <summary>The number of effects that have a handler.</summary>
    public static int Count => Factories.Count;

    /// <summary>The names of the effects that have a handler, in no particular order.</summary>
    public static IEnumerable<string> Names => Factories.Keys;

    /// <summary>Whether the effect of the name has a handler, rather than being a stub.</summary>
    public static bool IsImplemented(string name) => Factories.ContainsKey(name);

    /// <summary>Creates the effect of a datapack template with the handler its name picks.</summary>
    /// <exception cref="NotSupportedException">The effect is a stub: its handler is not ported yet.</exception>
    public static Effect Create(EffectTemplate template) =>
        Factories.TryGetValue(template.Name, out var factory)
            ? factory(template)
            : throw new NotSupportedException($"The effect {template.Name} has no handler yet; its wave of M6d is not ported.");
}
