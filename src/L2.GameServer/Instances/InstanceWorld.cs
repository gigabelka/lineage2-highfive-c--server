#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/instancezone/Instance.java (the occupancy, the NPC set and the flags) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.World;

namespace L2.GameServer.Instances;

/// <summary>
/// A copy of part of the world. Every object carries its instance id, and the registry hides the objects of another instance
/// from every traversal. This class keeps who is inside, by object id, and which NPCs were placed in it, so that the instance
/// can be emptied when it is destroyed.
/// </summary>
/// <remarks>
/// The reference splits an instance into the engine data object (this class) and a script-facing facade with an allowance list,
/// parameters and timers. Nothing in this port calls the facade, so it is not ported. The occupancy is maintained by the registry
/// whenever an object's instance id changes; nothing else writes it.
/// </remarks>
public sealed class InstanceWorld
{
    private readonly object _gate = new();
    private readonly HashSet<int> _players = [];
    private readonly Dictionary<int, Npc> _npcs = [];

    public InstanceWorld(int id, bool pvp, Location? exitLocation)
    {
        Id = id;
        Pvp = pvp;
        ExitLocation = exitLocation;
    }

    public int Id { get; }

    /// <summary>
    /// Whether the instance is a PvP instance. Only the flag is ported (PvP is optional milestone O1): inside a PvP instance there is no
    /// peace restriction, and the damage path reads the flag in M5.
    /// </summary>
    public bool Pvp { get; }

    /// <summary>Where the occupants are sent when the instance is destroyed. Null for the reserved instances.</summary>
    public Location? ExitLocation { get; }

    public IReadOnlyList<int> PlayerIds
    {
        get
        {
            lock (_gate)
            {
                return [.. _players];
            }
        }
    }

    public IReadOnlyList<Npc> Npcs
    {
        get
        {
            lock (_gate)
            {
                return [.. _npcs.Values];
            }
        }
    }

    public bool ContainsPlayer(int objectId)
    {
        lock (_gate)
        {
            return _players.Contains(objectId);
        }
    }

    internal void AddPlayer(int objectId)
    {
        lock (_gate)
        {
            _players.Add(objectId);
        }
    }

    internal void RemovePlayer(int objectId)
    {
        lock (_gate)
        {
            _players.Remove(objectId);
        }
    }

    internal void AddNpc(Npc npc)
    {
        lock (_gate)
        {
            _npcs[npc.ObjectId] = npc;
        }
    }

    internal void RemoveNpc(int objectId)
    {
        lock (_gate)
        {
            _npcs.Remove(objectId);
        }
    }
}
