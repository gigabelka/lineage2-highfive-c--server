#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/effects/Resurrection.java, DispelBySlot.java, DispelBySlotProbability.java, DispelAll.java and DispelByCategory.java (the resurrection of a character, which asks it for an answer, the removal of the buffs of the given abnormal types, by their levels, by a chance, or all of them, and the cancel of a slot of buffs or debuffs) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Util;
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Skills;
using L2.GameServer.Stats;

namespace L2.GameServer.Effects;

/// <summary>
/// A resurrection by a character: it offers the dead target a resurrection, which the target answers. The offer is made on the target, and the answer is a
/// packet, not ported yet. A monster's resurrection needs the decay of M7, and a summon's is not ported, so both are refused for now.
/// </summary>
/// <exception cref="NotSupportedException">The caster is not a character, or the target is not one.</exception>
public sealed class Resurrection(EffectTemplate template) : Effect(template)
{
    private readonly int _power = template.Parameters.GetInt("power", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effector is not Player)
        {
            throw new NotSupportedException("A monster's resurrection needs the decay of M7; the port has none yet.");
        }

        if (effected is not Player player)
        {
            throw new NotSupportedException("The resurrection of a summon is not ported; a dead servitor decays and is summoned again.");
        }

        player.RequestRevive(effector, _power);
    }
}

/// <summary>
/// Removes the buffs of the abnormal types the datapack names, at the levels it names: a buff of the type is taken off when its level is at most the given
/// one, or when the given level is negative. A raid is not dispelled, as the reference does not dispel one. Each entry is a type and a level, separated by a
/// comma; the table of the skill gives the entry for each level of the skill.
/// </summary>
/// <exception cref="InvalidDataException">An entry is not an abnormal type of the datapack, followed by a level.</exception>
public sealed class DispelBySlot : Effect
{
    private readonly Dictionary<AbnormalType, int> _dispelAbnormals;

    public DispelBySlot(EffectTemplate template)
        : base(template)
    {
        var dispel = template.Parameters.Get("dispel");
        var abnormals = new Dictionary<AbnormalType, int>();
        if (!string.IsNullOrEmpty(dispel))
        {
            foreach (var entry in dispel.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = entry.Split(',', StringSplitOptions.TrimEntries);
                if (parts.Length != 2 || !int.TryParse(parts[1], out var level))
                {
                    throw new InvalidDataException($"The dispel entry '{entry}' is not of the form type,level.");
                }

                abnormals[AbnormalTypes.Datapack.Parse(parts[0])] = level;
            }
        }

        _dispelAbnormals = abnormals;
    }

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (_dispelAbnormals.Count == 0 || effected.IsRaid)
        {
            return;
        }

        foreach (var (type, level) in _dispelAbnormals)
        {
            // A character is never a transformed creature in the port, and the reference takes its transformation off instead of the buff.
            if (type == AbnormalType.Transform && effected is Player)
            {
                continue;
            }

            var toDispel = effected.Effects.FindByAbnormalType(type);
            if (toDispel is null)
            {
                continue;
            }

            if (type == toDispel.Skill.AbnormalType && (level < 0 || level >= toDispel.Skill.AbnormalLevel))
            {
                effected.Effects.StopSkillEffects(SkillFinishType.Removed, type);
            }
        }
    }
}

/// <summary>
/// Removes every effect of the target, buffs and debuffs alike, and the raids too. The reference can give the buffs back after a delay, which is the
/// CancelReturn setting; it is off in the shipped configuration, and the port does not read it, so the buffs are not given back.
/// </summary>
public sealed class DispelAll(EffectTemplate template) : Effect(template)
{
    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill) => effected.Effects.StopAllEffects();
}

/// <summary>
/// Removes the buffs of the abnormal types the datapack names, each with the chance the datapack gives. The types are separated by semicolons, and each may be
/// followed by a comma and a level that this effect does not read, as the reference does not read it either. A raid is not dispelled, and an abnormal type
/// the target does not have costs nothing. The reference's return of the buffs after a delay is not ported, as for <see cref="DispelAll"/>.
/// </summary>
/// <exception cref="InvalidDataException">The rate is not a number, or a name is not an abnormal type of the datapack.</exception>
public sealed class DispelBySlotProbability : Effect
{
    private readonly List<AbnormalType> _dispelAbnormals;
    private readonly int _rate;

    public DispelBySlotProbability(EffectTemplate template)
        : base(template)
    {
        _rate = template.Parameters.GetInt("rate", 0);
        var dispel = template.Parameters.Get("dispel");
        var abnormals = new List<AbnormalType>();
        if (!string.IsNullOrEmpty(dispel))
        {
            foreach (var entry in dispel.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                abnormals.Add(AbnormalTypes.Datapack.Parse(entry.Split(',', StringSplitOptions.TrimEntries)[0]));
            }
        }

        // The reference keeps the types in the order of its enumeration, so the random draws come in that order too.
        _dispelAbnormals = abnormals.OrderBy(type => (int)type).ToList();
    }

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (_dispelAbnormals.Count == 0 || effected.IsRaid)
        {
            return;
        }

        foreach (var type in _dispelAbnormals)
        {
            if (Rnd.Get(100) < _rate && effected.Effects.FindByAbnormalType(type) is not null)
            {
                effected.Effects.StopSkillEffects(SkillFinishType.Removed, type);
            }
        }
    }
}

/// <summary>
/// Takes off the buffs of a slot, or its debuffs, from the target: the "buff" slot takes the buffs, the triggered buffs and the dances, and the "debuff" slot the
/// debuffs. Each one is taken off by its own roll, and the number taken is at most the datapack's maximum; the roll is <see cref="Formulas.CalcCancelStealEffects"/>.
/// A raid and a dead target are not touched. The reference can give the buffs back after a delay, which is the CancelReturn setting, not ported, as for <see cref="DispelAll"/>.
/// </summary>
public sealed class DispelByCategory(EffectTemplate template) : Effect(template)
{
    private readonly string? _slot = template.Parameters.Get("slot");
    private readonly int _rate = template.Parameters.GetInt("rate", 0);
    private readonly int _max = template.Parameters.GetInt("max", 0);

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead || effected.IsRaid)
        {
            return;
        }

        foreach (var info in Formulas.CalcCancelStealEffects(effector, effected, skill, _slot, _rate, _max))
        {
            effected.Effects.StopSkillEffects(SkillFinishType.Removed, info.Skill);
        }
    }
}
