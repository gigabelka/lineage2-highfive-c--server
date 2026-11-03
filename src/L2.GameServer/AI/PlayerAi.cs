#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/ai/PlayerAI.java (the attack intention of a character: it walks to its target and strikes it again each time its attack ends) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Items;

namespace L2.GameServer.AI;

/// <summary>
/// The intelligence of a character that is driven without a client, which is the bridge's agent, or with one. Given an attack, it walks to the target
/// until the target is in reach, stops there, and strikes whenever its last attack has ended, until the target dies or leaves the world, or the intention
/// is cleared. Given an item on the ground, it walks to it and picks it up. A cast in progress holds both back, as the reference's thinking does.
/// </summary>
/// <remarks>
/// The reference's character intelligence also follows a party member and talks to NPCs; neither is in the port yet. A character that a client drives has
/// the same intelligence, as the port's client sends a click rather than each attack.
/// </remarks>
public sealed class PlayerAi(Player actor) : CreatureAi(actor)
{
    /// <summary>The item the character walks to, or null when it picks up nothing.</summary>
    public GroundItem? PickUpTarget { get; private set; }

    /// <summary>Asks the character to fight the target: it walks into reach, then strikes until the target is gone or the intention is cleared.</summary>
    public void SetIntentionAttack(Creature target) => SetIntention(Intention.Attack, target);

    /// <summary>Asks the character to pick the item up: it walks into reach of it, then takes it.</summary>
    public void SetIntentionPickUp(GroundItem item)
    {
        if (Actor.IsDead || Actor.IsCastingNow)
        {
            return;
        }

        PickUpTarget = item;
        SetIntention(Intention.PickUp, null);
    }

    /// <summary>Asks the character to do nothing. A walk or an attack already under way is left to finish, as the reference leaves it.</summary>
    public void SetIntentionIdle() => SetIntention(Intention.Idle, null);

    /// <summary>Another intention drops the item the character was walking to.</summary>
    public override void SetIntention(Intention intention, Creature? target)
    {
        if (intention != Intention.PickUp)
        {
            PickUpTarget = null;
        }

        base.SetIntention(intention, target);
    }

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

        FightTarget(target);
    }

    /// <summary>
    /// Thinks for the pickup: an item that is gone ends the intention; an item out of reach is walked to; an item in reach is taken.
    /// </summary>
    protected override void ThinkPickUp()
    {
        if (Actor.IsCastingNow)
        {
            return;
        }

        var item = PickUpTarget;
        if (item is null || !item.IsSpawned)
        {
            SetIntentionIdle();
            return;
        }

        if (Actor.CalculateDistance2D(item) > Player.PickUpOffset + Actor.CollisionRadius)
        {
            if (!Actor.IsMoving)
            {
                MoveTo(item.X, item.Y, item.Z);
            }

            return;
        }

        Actor.StopMove();
        SetIntentionIdle();
        (Actor as Player)?.PickUp(item);
    }

    /// <summary>The automatic shots are used before the blow, as the reference's client uses them on its attack.</summary>
    protected override void BeforeStrike()
    {
        if (Actor is Player player)
        {
            player.UseAutoShots();
        }
    }
}
