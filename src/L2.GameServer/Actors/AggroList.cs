#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/holders/npc/AggroInfo.java (the damage and the hate of an attacker, which saturate at a large limit, and the hate that an attacker out of sight loses) and entity/actor/Attackable.java (addDamageHate, getMostHated, stopHating and clearAggroList) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// The hate list of an attackable: the creatures it has damaged or seen, each with its damage and its hate. The hate decides the target of the monster,
/// and the damage is kept for the drops and the rewards. A creature that is dead, that has left the world, or that is out of its surrounding regions has no
/// hate for now, and keeps its entry until it returns.
/// </summary>
/// <remarks>
/// The thinking of the monster and the attacks that land on it run on different threads of the scheduler, so every member takes the same lock. The reference
/// keeps the list in a concurrent map for the same reason.
/// </remarks>
public sealed class AggroList
{
    /// <summary>The value at which a total saturates, as the reference's aggro record caps its sums.</summary>
    private const long Limit = 1_000_000_000_000_000L;

    private readonly object _gate = new();
    private readonly Dictionary<Creature, AggroEntry> _entries = [];

    /// <summary>Whether the creature has an entry.</summary>
    public bool Contains(Creature creature)
    {
        lock (_gate)
        {
            return _entries.ContainsKey(creature);
        }
    }

    /// <summary>Whether the list has no entry.</summary>
    public bool IsEmpty
    {
        get
        {
            lock (_gate)
            {
                return _entries.Count == 0;
            }
        }
    }

    /// <summary>The damage the creature has dealt, which the list keeps for the rewards, or zero.</summary>
    public long DamageOf(Creature creature)
    {
        lock (_gate)
        {
            return _entries.TryGetValue(creature, out var entry) ? entry.Damage : 0;
        }
    }

    /// <summary>
    /// The hate of the creature against the owner of the list. A creature the owner cannot see has none, and its hate is reset, as the reference resets it.
    /// </summary>
    public long HateOf(Creature creature, Creature owner)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(creature, out var entry))
            {
                return 0;
            }

            if (creature.IsDead || !creature.IsSpawned || !IsInSurroundingRegions(owner, creature))
            {
                entry.Hate = 0;
            }

            return entry.Hate;
        }
    }

    /// <summary>Adds damage and hate for a creature, creating its entry when it has none.</summary>
    public void Add(Creature attacker, long damage, long hate)
    {
        lock (_gate)
        {
            if (!_entries.TryGetValue(attacker, out var entry))
            {
                entry = new AggroEntry(attacker);
                _entries[attacker] = entry;
            }

            entry.AddDamage(damage);
            entry.AddHate(hate);
        }
    }

    /// <summary>Resets the hate of a creature to zero, and keeps its entry.</summary>
    public void StopHate(Creature creature)
    {
        lock (_gate)
        {
            if (_entries.TryGetValue(creature, out var entry))
            {
                entry.Hate = 0;
            }
        }
    }

    /// <summary>Takes a creature off the list.</summary>
    public void Remove(Creature creature)
    {
        lock (_gate)
        {
            _entries.Remove(creature);
        }
    }

    /// <summary>Takes every creature off the list.</summary>
    public void Clear()
    {
        lock (_gate)
        {
            _entries.Clear();
        }
    }

    /// <summary>
    /// The creature with the most hate, or null when no creature has any. The first creature with the highest hate wins, so a tie keeps the one that
    /// was added first, as the reference's iteration does.
    /// </summary>
    public Creature? MostHated(Creature owner)
    {
        lock (_gate)
        {
            Creature? most = null;
            long maxHate = 0;
            foreach (var entry in _entries.Values)
            {
                var hate = HateOf(entry.Attacker, owner);
                if (hate > maxHate)
                {
                    most = entry.Attacker;
                    maxHate = hate;
                }
            }

            return most;
        }
    }

    /// <summary>The creatures on the list, in the order they were added.</summary>
    public IReadOnlyList<Creature> Attackers
    {
        get
        {
            lock (_gate)
            {
                return [.. _entries.Keys];
            }
        }
    }

    private static bool IsInSurroundingRegions(Creature owner, Creature creature) =>
        owner.Region is not null && creature.Region is not null && owner.Region.Surrounding.Contains(creature.Region);

    /// <summary>The damage and the hate of one creature. Both saturate at the limit when they grow, and a negative change lowers them.</summary>
    private sealed class AggroEntry(Creature attacker)
    {
        public Creature Attacker { get; } = attacker;

        public long Damage { get; private set; }

        public long Hate { get; set; }

        public void AddDamage(long value) => Damage = Add(Damage, value);

        public void AddHate(long value) => Hate = Add(Hate, value);

        private static long Add(long total, long value)
        {
            if (value == 0)
            {
                return total;
            }

            if (value < 0)
            {
                return total + value;
            }

            return total >= Limit - value ? Limit : total + value;
        }
    }
}
