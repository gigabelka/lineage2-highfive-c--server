#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/ai/Intention.java (the states of an artificial intelligence, of which the port uses those that monsters need) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.AI;

/// <summary>
/// What a creature's intelligence is doing. A monster is <see cref="Idle"/> when no one is near it, <see cref="Active"/> when it watches for a character to
/// attack, <see cref="Attack"/> when it has a target, and <see cref="Cast"/> while it starts a skill. A summon is <see cref="Follow"/> when no attack is
/// commanded, and a character <see cref="PickUp"/> when it walks to an item on the ground. The other states of the reference (rest and interact) belong to
/// the characters and the folk, which the port does not have yet.
/// </summary>
public enum Intention
{
    /// <summary>Nothing to do: the intelligence does not think.</summary>
    Idle,

    /// <summary>Watching the surroundings for a target to attack.</summary>
    Active,

    /// <summary>Fighting a target: chasing it, attacking it and choosing its skills.</summary>
    Attack,

    /// <summary>Starting a skill.</summary>
    Cast,

    /// <summary>Walking after the owner of a summon, and staying within reach of it.</summary>
    Follow,

    /// <summary>Walking to an item on the ground and picking it up.</summary>
    PickUp,
}
