#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/events/Containers.java (the global container that the listeners of every creature subscribe to) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;

namespace L2.GameServer.World;

/// <summary>
/// The notices of every creature in the world, for the listeners that watch the whole world rather than one creature. The bridge's event log is the
/// first of them. A creature's own listeners still get its notices, and these are the same notices, raised once more on the world.
/// </summary>
public sealed class WorldNotices
{
    /// <summary>A physical attack damaged a creature. Raised after the listeners of the attacker and of the target.</summary>
    public event Action<DamageNotice>? DamageDealt;

    /// <summary>A creature died. The killer is the creature whose damage killed it, or null when none is known.</summary>
    public event Action<DeathNotice>? CreatureDied;

    internal void OnDamage(DamageNotice notice) => DamageDealt?.Invoke(notice);

    internal void OnDeath(DeathNotice notice) => CreatureDied?.Invoke(notice);
}
