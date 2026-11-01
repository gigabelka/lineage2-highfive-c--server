#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/effects/Root.java, Sleep.java, Stun.java, Invincible.java, SilentMove.java, Paralyze.java, Petrification.java, Mute.java, PhysicalMute.java, Fear.java and BlockAbnormalSlot.java (the effects that hold, silence or protect a creature through their flags, and the block of an abnormal state) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Skills;

namespace L2.GameServer.Effects;

/// <summary>
/// A root: the creature cannot move while it lasts. The flag is the effect's, from the catalogue; the root stops a movement that is under way when it starts.
/// The reference also wakes the creature's AI on the root and on its end, which comes with the AI of M7.
/// </summary>
public sealed class Root(EffectTemplate template) : Effect(template)
{
    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill) => effected.StopMove();
}

/// <summary>
/// A sleep: the creature neither attacks, casts nor moves while it lasts. Its attack and its cast are aborted when it starts. The flag is the effect's.
/// </summary>
public sealed class Sleep(EffectTemplate template) : Effect(template)
{
    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        effected.AbortAttack();
        effected.AbortCast();
        effected.StopMove();
    }
}

/// <summary>
/// A stun: the creature cannot act while it lasts. The flag is the effect's, from the catalogue. A raid is not stunned, so the effect does not start on one:
/// the reference leaves the flag unset for a raid, and the port keeps the effect off the list instead.
/// </summary>
public sealed class Stun(EffectTemplate template) : Effect(template)
{
    /// <inheritdoc />
    public override bool CanStart(Creature effector, Creature effected, Skill skill) => !effected.IsRaid;
}

/// <summary>An invincibility: the creature cannot be hurt while it lasts. The flag is the effect's, from the catalogue, and the damage paths read it.</summary>
public sealed class Invincible(EffectTemplate template) : Effect(template)
{
}

/// <summary>
/// A silent move: the creature moves without a sound while it lasts, which the flag gives. Its tick takes the power, times the ticks, from its MP, and when the
/// MP cannot pay, the tick says the effect does not go on, which stops a toggle. A dead creature takes no tick.
/// </summary>
public sealed class SilentMove(EffectTemplate template) : Effect(template)
{
    private readonly double _power = template.Parameters.GetDouble("power", 0);

    /// <inheritdoc />
    public override bool OnActionTime(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsDead)
        {
            return false;
        }

        var manaDam = _power * TicksMultiplier(effected);
        if (manaDam > effected.CurrentMp)
        {
            return false;
        }

        effected.ReduceCurrentMp(manaDam);
        return skill.IsToggle;
    }
}

/// <summary>
/// A paralysis: the attack and the cast of the creature are aborted, and it stops moving, when it starts, and it cannot act while it lasts. The flag is the
/// effect's. The reference also wakes the AI of the creature, which comes with M7.
/// </summary>
public sealed class Paralyze(EffectTemplate template) : Effect(template)
{
    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill) => effected.StartParalyze();
}

/// <summary>
/// A petrification: a paralysis that also makes the creature invulnerable. Both flags are the effect's, from the catalogue, and the paralysis is started as
/// <see cref="Paralyze"/> starts it.
/// </summary>
public sealed class Petrification(EffectTemplate template) : Effect(template)
{
    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill) => effected.StartParalyze();
}

/// <summary>A mute: the creature cannot cast while it lasts, so its cast is aborted when it starts. The flag is the effect's.</summary>
public sealed class Mute(EffectTemplate template) : Effect(template)
{
    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill) => effected.AbortCast();
}

/// <summary>
/// A physical mute: the creature cannot attack while it lasts. The flag is the effect's and does all of it; the reference wakes the AI of the creature on it,
/// which comes with M7.
/// </summary>
public sealed class PhysicalMute(EffectTemplate template) : Effect(template)
{
}

/// <summary>
/// A fear: the creature runs from its enemies while it lasts, and its cast is aborted when it starts, if the cast can still be aborted. The flag is the
/// effect's. The reference makes the feared creature run through its AI, which comes with M7. It starts on a character, a summon and an attackable monster,
/// and the reference's siege guards, which the port does not have, are the ones it leaves out.
/// </summary>
public sealed class Fear(EffectTemplate template) : Effect(template)
{
    /// <inheritdoc />
    public override bool CanStart(Creature effector, Creature effected, Skill skill) =>
        effected.IsPlayer || effected.IsSummon || effected.IsAttackable;

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effected.IsCastingNow && effected.CanAbortCast)
        {
            effected.AbortCast();
        }
    }
}

/// <summary>
/// A block of abnormal states: while it lasts, the creature receives no buff of the abnormal types the datapack names, which are separated by semicolons.
/// The buffs the creature already has stay on it, as the reference does not take them off.
/// </summary>
public sealed class BlockAbnormalSlot : Effect
{
    private readonly IReadOnlyList<AbnormalType> _blockedAbnormals;

    /// <exception cref="InvalidDataException">An entry is not an abnormal type of the datapack.</exception>
    public BlockAbnormalSlot(EffectTemplate template)
        : base(template)
    {
        var slot = template.Parameters.Get("slot");
        var blocked = new List<AbnormalType>();
        if (!string.IsNullOrEmpty(slot))
        {
            foreach (var name in slot.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                blocked.Add(AbnormalTypes.Datapack.Parse(name));
            }
        }

        _blockedAbnormals = blocked;
    }

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        foreach (var type in _blockedAbnormals)
        {
            effected.Effects.BlockAbnormalType(type);
        }
    }

    /// <inheritdoc />
    public override void OnExit(Creature effector, Creature effected, Skill skill)
    {
        foreach (var type in _blockedAbnormals)
        {
            effected.Effects.UnblockAbnormalType(type);
        }
    }
}
