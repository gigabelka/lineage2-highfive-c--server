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
        ["AttackTrait"] = template => new AttackTrait(template),
        ["BlockAbnormalSlot"] = template => new BlockAbnormalSlot(template),
        ["Buff"] = template => new Buff(template),
        ["ConsumeBody"] = template => new ConsumeBody(template),
        ["CpDamPercent"] = template => new CpDamPercent(template),
        ["CpHeal"] = template => new CpHeal(template),
        ["CpHealOverTime"] = template => new CpHealOverTime(template),
        ["CpHealPercent"] = template => new CpHealPercent(template),
        ["DamOverTime"] = template => new DamOverTime(template),
        ["DamOverTimePercent"] = template => new DamOverTimePercent(template),
        ["Debuff"] = template => new Debuff(template),
        ["DefenceTrait"] = template => new DefenceTrait(template),
        ["DeleteHate"] = template => new DeleteHate(template),
        ["DispelAll"] = template => new DispelAll(template),
        ["DispelByCategory"] = template => new DispelByCategory(template),
        ["DispelBySlot"] = template => new DispelBySlot(template),
        ["DispelBySlotProbability"] = template => new DispelBySlotProbability(template),
        ["EnableCloak"] = template => new EnableCloak(template),
        ["FatalBlow"] = template => new FatalBlow(template),
        ["Fear"] = template => new Fear(template),
        ["GetAgro"] = template => new GetAgro(template),
        ["Heal"] = template => new Heal(template),
        ["HealOverTime"] = template => new HealOverTime(template),
        ["HealPercent"] = template => new HealPercent(template),
        ["HpByLevel"] = template => new HpByLevel(template),
        ["HpDrain"] = template => new HpDrain(template),
        ["ImmobileBuff"] = template => new ImmobileBuff(template),
        ["Invincible"] = template => new Invincible(template),
        ["Lethal"] = template => new Lethal(template),
        ["MagicalDamage"] = template => new MagicalDamage(template),
        ["MagicalDamageMp"] = template => new MagicalDamageMp(template),
        ["MagicalSoulDamage"] = template => new MagicalSoulDamage(template),
        ["ManaDamOverTime"] = template => new ManaDamOverTime(template),
        ["ManaHeal"] = template => new ManaHeal(template),
        ["ManaHealByLevel"] = template => new ManaHealByLevel(template),
        ["ManaHealOverTime"] = template => new ManaHealOverTime(template),
        ["ManaHealPercent"] = template => new ManaHealPercent(template),
        ["MaxCp"] = template => new MaxCp(template),
        ["MaxHp"] = template => new MaxHp(template),
        ["MpConsumePerLevel"] = template => new MpConsumePerLevel(template),
        ["Mute"] = template => new Mute(template),
        ["Paralyze"] = template => new Paralyze(template),
        ["Petrification"] = template => new Petrification(template),
        ["PhysicalDamage"] = template => new PhysicalDamage(template),
        ["PhysicalMute"] = template => new PhysicalMute(template),
        ["PhysicalSoulDamage"] = template => new PhysicalSoulDamage(template),
        ["Resurrection"] = template => new Resurrection(template),
        ["Restoration"] = template => new Restoration(template),
        ["RestorationRandom"] = template => new RestorationRandom(template),
        ["Root"] = template => new Root(template),
        ["SilentMove"] = template => new SilentMove(template),
        ["Sleep"] = template => new Sleep(template),
        ["StaticDamage"] = template => new StaticDamage(template),
        ["Summon"] = template => new SummonEffect(template),
        ["Stun"] = template => new Stun(template),
        ["TriggerSkillByAvoid"] = template => new TriggerSkillByAvoid(template),
        ["TriggerSkillByDamageDealt"] = template => new TriggerSkillByDamageDealt(template),
        ["TriggerSkillByDamageReceived"] = template => new TriggerSkillByDamageReceived(template),
        ["TargetMe"] = template => new TargetMe(template),
        ["TriggerSkillBySkill"] = template => new TriggerSkillBySkill(template),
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
