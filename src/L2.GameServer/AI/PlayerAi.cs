#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/ai/PlayerAI.java (the attack intention of a character: it walks to its target and strikes it again each time its attack ends) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;

namespace L2.GameServer.AI;

/// <summary>
/// The intelligence of a character that is driven without a client, which is the bridge's agent. Given an attack, it walks to the target until the target is
/// in reach, stops there, and strikes whenever its last attack has ended, until the target dies or leaves the world, or the intention is cleared. A cast
/// in progress holds the attack back, as the reference's thinking does.
/// </summary>
/// <remarks>
/// The reference's character intelligence also follows a party member, picks up items, talks to NPCs and answers a client's requests; none of that is in the
/// port yet. A character that a client drives has no intelligence at all: its client sends each move and attack, as the reference's client does.
/// </remarks>
public sealed class PlayerAi(Player actor) : CreatureAi(actor)
{
    /// <summary>Asks the character to fight the target: it walks into reach, then strikes until the target is gone or the intention is cleared.</summary>
    public void SetIntentionAttack(Creature target) => SetIntention(Intention.Attack, target);

    /// <summary>Asks the character to do nothing. A walk or an attack already under way is left to finish, as the reference leaves it.</summary>
    public void SetIntentionIdle() => SetIntention(Intention.Idle, null);

    /// <summary>
    /// Thinks for the attack. A target that is dead or has left the world ends the intention. A target out of reach is walked to, when the character is not
    /// walking already; a target in reach is struck, after the walk is stopped.
    /// </summary>
    protected override void ThinkAttack()
    {
        var target = Target;
        if (target is null || target.IsDead || !target.IsSpawned)
        {
            SetIntentionIdle();
            return;
        }

        if (Actor.IsCastingNow)
        {
            return;
        }

        var range = Actor.PhysicalAttackRange + (int)(Actor.CollisionRadius + target.CollisionRadius);
        if (Actor.CalculateDistance2D(target) > range)
        {
            if (!Actor.IsMoving)
            {
                MoveToPawn(target, range);
            }

            return;
        }

        if (Actor.IsMoving)
        {
            Actor.StopMove();
        }

        if (!Actor.IsAttackingNow)
        {
            // The automatic shots are used before the blow, as the reference's client uses them on its attack.
            if (Actor is Player player)
            {
                player.UseAutoShots();
            }

            Strike(target);
        }
    }
}
