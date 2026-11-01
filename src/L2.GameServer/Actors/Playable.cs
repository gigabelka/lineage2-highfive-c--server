#nullable enable
using L2.GameServer.Stats;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// A creature that a player controls: a character or a summon. Only playable objects activate the region grid, because only they
/// are expected to be where the players are.
/// </summary>
public abstract class Playable(WorldRegistry registry, int objectId, string name, CreatureBaseStats baseStats, int level)
    : Creature(registry, objectId, name, baseStats, level)
{
    /// <summary>
    /// The creature that holds the target of this one, through the TargetMe effect of an Aggression skill, or null. The port has no target of a character
    /// yet, so the lock is recorded and nothing reads it.
    /// </summary>
    public Creature? LockedTarget { get; set; }
}
