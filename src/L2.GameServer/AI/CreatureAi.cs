#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/ai/CreatureAI.java (the thinking of a creature for each intention, and the attack and the skill that it asks for) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Combat;
using L2.GameServer.Skills;

namespace L2.GameServer.AI;

/// <summary>
/// The intelligence of a creature that fights: it runs its thinking for each intention, and it asks the attack and the skill flows for the blows and the
/// casts. The thinking of each intention is a hook, which the monsters' intelligence fills.
/// </summary>
public class CreatureAi(Creature actor) : AbstractAi(actor)
{
    public override void Think()
    {
        switch (Intention)
        {
            case Intention.Active:
                ThinkActive();
                break;
            case Intention.Attack:
                ThinkAttack();
                break;
            case Intention.Cast:
                ThinkCast();
                break;
        }
    }

    /// <summary>Watches the surroundings for a target. The base creature has none to watch for.</summary>
    protected virtual void ThinkActive()
    {
    }

    /// <summary>Fights the target. The base creature does not fight.</summary>
    protected virtual void ThinkAttack()
    {
    }

    /// <summary>Waits for the cast that the creature started. The casts are run by the cast task, so there is nothing to do here.</summary>
    protected virtual void ThinkCast()
    {
    }

    /// <summary>Starts a blow at the target. The attack flow decides whether it can start, and when its hit lands.</summary>
    protected AttackStart Strike(Creature target) => AttackFlow.Start(Actor, target);

    /// <summary>Starts a skill at the target. The cast flow decides whether it can start, and when it lands.</summary>
    protected SkillCastStart Cast(Skill skill, Creature? target) => SkillCastFlow.Start(Actor, skill, target);
}
