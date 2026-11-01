#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/effects/Resurrection.java and DispelBySlot.java (the resurrection of a character, which asks it for an answer, and the removal of the buffs of the given abnormal types, by their levels) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Skills;

namespace L2.GameServer.Effects;

/// <summary>
/// A resurrection by a character: it offers the dead target a resurrection, which the target answers. The offer is made on the target, and the answer is a
/// packet, not ported yet. A monster's resurrection needs the decay of M7, and a summon's needs M10a, so both are refused for now.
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
            throw new NotSupportedException("The resurrection of a summon needs its owner and comes with M10a.");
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
