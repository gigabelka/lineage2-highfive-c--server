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

    /// <summary>Sets the level of the creature, as the administrative commands do. The caller checks the range and refills the vitals.</summary>
    public void SetLevel(int level) => Level = level;

    /// <summary>Adds levels to the creature, as <c>//add_level</c> does. A level below one is raised to one.</summary>
    public void AddLevel(int delta) => Level = Math.Max(1, Level + delta);
}
