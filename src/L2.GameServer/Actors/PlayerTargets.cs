#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Player.java (setTarget), java/org/l2jmobius/gameserver/handler/actionhandlers/NpcClick.java
// (the first click selects the object, the second attacks the creature) and network/clientpackets/Action.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Items;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

public sealed partial class Player
{
    /// <summary>The difference in height beyond which the reference refuses a target: its guard against a target on another floor.</summary>
    private const int MaxTargetHeightDifference = 3000;

    /// <summary>
    /// Selects an object as the character's target, as the reference's <c>setTarget</c> does. The character is shown the selection and the HP of the
    /// creature, the creature lists the character as a status listener, and the characters that see the character are shown the selection. Clearing a
    /// target tells the character and the characters that see it. An object that is not in the world, or that is too far away in height, is refused, and
    /// the refusal clears the target.
    /// </summary>
    public void SelectTarget(WorldObject? newTarget)
    {
        if (newTarget is not null && (!newTarget.IsSpawned || Math.Abs(newTarget.Z - Z) > MaxTargetHeightDifference))
        {
            newTarget = null;
        }

        var previous = Target;
        if (ReferenceEquals(previous, newTarget))
        {
            if (newTarget is Creature same && !ReferenceEquals(same, this))
            {
                Notifier?.SendValidateLocation(same);
            }

            return;
        }

        if (previous is Creature oldCreature)
        {
            oldCreature.RemoveStatusListener(this);
        }

        if (newTarget is Creature creature)
        {
            if (!ReferenceEquals(creature, this))
            {
                Notifier?.SendValidateLocation(creature);
            }

            Notifier?.SendMyTargetSelected(creature, creature.IsAttackable ? Level - creature.Level : 0);
            creature.AddStatusListener(this);
            Notifier?.SendStatus(creature);
            WorldVisibility.BroadcastTargetSelected(this, creature);
        }

        if (newTarget is null && previous is not null)
        {
            WorldVisibility.BroadcastTargetUnselected(this);
        }

        Target = newTarget;
    }

    /// <summary>
    /// The character clicks an object, as the reference's <c>NpcClick</c> handles it. The first click selects the object. A second click on the selected
    /// creature starts the attack on it, when the creature can be attacked and is alive. A shift click only selects, and so does a click on any object
    /// that is not a creature that can be attacked.
    /// </summary>
    public void Click(WorldObject obj, bool shift)
    {
        // A ground item is walked to and taken, as the reference's ItemClick sets the pickup intention; it is not selected.
        if (obj is GroundItem groundItem)
        {
            Ai.SetIntentionPickUp(groundItem);
            return;
        }

        var selected = ReferenceEquals(Target, obj);
        SelectTarget(obj);
        if (shift || !selected || !ReferenceEquals(Target, obj))
        {
            return;
        }

        if (obj is Attackable attackable && !attackable.IsDead)
        {
            Ai.SetIntentionAttack(attackable);
        }
    }

    /// <summary>
    /// Clears the target without sending anything, as a character that leaves the world holds none. The creature it had selected stops listing it as a
    /// status listener.
    /// </summary>
    public void ForgetTarget()
    {
        if (Target is Creature creature)
        {
            creature.RemoveStatusListener(this);
        }

        Target = null;
    }
}
