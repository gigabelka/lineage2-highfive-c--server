#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/ai/AbstractAI.java (the intention of a creature, its target, and the movement it asks for) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;

namespace L2.GameServer.AI;

/// <summary>
/// The intelligence of a creature: the intention it has, the target of that intention, and the movement it asks the creature for. The owner calls
/// <see cref="Think"/> on the period of its task; the port has no thread per creature, and no path-finding (the movement is a straight line).
/// </summary>
public abstract class AbstractAi(Creature actor)
{
    /// <summary>The creature the intelligence controls.</summary>
    public Creature Actor { get; } = actor;

    /// <summary>What the intelligence is doing now.</summary>
    public Intention Intention { get; protected set; } = Intention.Idle;

    /// <summary>The creature the intention is about: the target of an attack. Null for the states that have none.</summary>
    public Creature? Target { get; protected set; }

    /// <summary>
    /// Sets the intention and its target. Only an attack has a target; another intention drops it. A subclass overrides this to start or stop the
    /// thinking that goes with an intention.
    /// </summary>
    public virtual void SetIntention(Intention intention, Creature? target)
    {
        // Leaving the attack stops the client's automatic attack, as the reference's setIntentionIdle, setIntentionActive, the move and the follow do. The
        // reference's stance task sends a further stop 15 seconds after a character's last attack; the port sends this one instead.
        if (intention != Intention.Attack)
        {
            Actor.StopClientAutoAttack();
        }

        Intention = intention;
        Target = intention == Intention.Attack ? target : null;
    }

    /// <summary>Runs one step of the intelligence, for its intention.</summary>
    public abstract void Think();

    /// <summary>Asks the creature to walk to a point. The creature keeps its own rules for moving: a move it cannot make is refused.</summary>
    protected void MoveTo(int x, int y, int z) => Actor.MoveToLocation(x, y, z);

    /// <summary>Asks the creature to walk to a pawn, and to stop the offset short of it, as the reference's <c>moveToPawn</c> does.</summary>
    protected void MoveToPawn(Creature pawn, int offset) => Actor.MoveToLocation(pawn.X, pawn.Y, pawn.Z, offset);
}
