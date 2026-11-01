#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/ai/SummonAI.java (the follow of the owner and the attack that a summon is commanded to make) and taskmanagers/CreatureFollowTaskManager.java (the distance a follower keeps, drawn between 50 and 100 units) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Util;
using L2.GameServer.Actors;

namespace L2.GameServer.AI;

/// <summary>
/// The intelligence of a summon. Without a commanded attack it follows its owner, and walks back whenever the owner is further off than the follow distance,
/// which the reference draws between 50 and 100 units. When it is commanded to attack, it fights the target as a character does, and goes back to following
/// when the target is dead or gone.
/// </summary>
public sealed class SummonAi(Summon actor) : CreatureAi(actor)
{
    private const int MinFollowRange = 50;
    private const int MaxFollowRange = 100;

    private Summon Summoned => (Summon)Actor;

    /// <summary>Asks the summon to walk after its owner.</summary>
    public void SetIntentionFollow() => SetIntention(Intention.Follow, null);

    /// <summary>Asks the summon to fight the target: it walks into reach, then strikes until the target is gone.</summary>
    public void SetIntentionAttack(Creature target) => SetIntention(Intention.Attack, target);

    /// <summary>Asks the summon to do nothing. A walk or a blow already under way is left to finish.</summary>
    public void SetIntentionIdle() => SetIntention(Intention.Idle, null);

    /// <summary>Walks back to the owner when it is further off than the follow distance. The distance is drawn again on each think, as the reference draws it.</summary>
    protected override void ThinkFollow()
    {
        var owner = Summoned.Owner;
        var range = Rnd.Get(MinFollowRange, MaxFollowRange);
        if (Actor.CalculateDistance3D(owner) > range)
        {
            MoveToPawn(owner, range);
        }
    }

    /// <summary>
    /// Fights the commanded target. A target that is dead, has left the world or the instance ends the command, and the summon goes back to following its owner.
    /// </summary>
    protected override void ThinkAttack()
    {
        var target = Target;
        if (target is null || target.IsDead || !target.IsSpawned || target.InstanceId != Actor.InstanceId)
        {
            SetIntentionFollow();
            return;
        }

        FightTarget(target);
    }
}
