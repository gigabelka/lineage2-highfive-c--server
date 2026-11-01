#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/effects/Root.java, Sleep.java and Stun.java (the effects that hold a creature still, asleep or stunned, through their flags) (MIT, Copyright (c) 2013 L2jMobius).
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
