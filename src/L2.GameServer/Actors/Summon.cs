#nullable enable
using L2.GameServer.Stats;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// A creature a player summons: a servitor, a pet or a baby pet. The summon types are added in M10; the owner is needed already,
/// because a summon follows its owner into and out of an instance.
/// </summary>
public abstract class Summon(WorldRegistry registry, int objectId, string name, Player owner, CreatureBaseStats baseStats, int level)
    : Playable(registry, objectId, name, baseStats, level)
{
    public Player Owner { get; } = owner;
}
