#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/managers/InstanceManager.java (the dynamic id allocation and the destruction) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.World;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Instances;

/// <summary>
/// Allocates the ids of the dynamic instances, creates them, and destroys them. The reference also builds instances from XML
/// templates, with doors, spawn groups and timers; the port creates the bare instance that the RL bridge asks for, and templates
/// come with the datapack in M4 and the features that use them later.
/// </summary>
public sealed class InstanceManager(WorldRegistry registry, ILogger<InstanceManager> logger) : IInstanceManager
{
    /// <summary>The first id of a dynamic instance. Ids below it are kept for the reserved and the static instances.</summary>
    public const int FirstDynamicId = 300000;

    private readonly object _gate = new();
    private int _nextDynamicId = FirstDynamicId;

    public int CreateInstance(bool pvp, Location exitLocation)
    {
        if (registry.Grid.Find(exitLocation.X, exitLocation.Y, exitLocation.Z) is null)
        {
            throw new ArgumentOutOfRangeException(nameof(exitLocation), exitLocation, "The exit location is outside the map.");
        }

        lock (_gate)
        {
            var id = AllocateId();
            registry.AddInstance(new InstanceWorld(id, pvp, exitLocation));
            logger.LogInformation("Instance {Id} created; PvP: {Pvp}; exit at {X} {Y} {Z}.", id, pvp, exitLocation.X, exitLocation.Y, exitLocation.Z);
            return id;
        }
    }

    public bool DestroyInstance(int instanceId)
    {
        if (instanceId <= WorldRegistry.UniverseInstanceId || !registry.TryGetInstance(instanceId, out var instance) || instance is null)
        {
            return false;
        }

        // The NPCs go first, so that nothing is left behind when the occupants are moved.
        foreach (var npc in instance.Npcs)
        {
            npc.DecayMe();
        }

        foreach (var playerId in instance.PlayerIds)
        {
            var player = registry.FindPlayer(playerId);
            if (player is null)
            {
                // A character that is no longer online is only a stale entry in the occupancy list.
                instance.RemovePlayer(playerId);
            }
            else if (instance.ExitLocation is { } exit)
            {
                registry.Teleport(player, exit.X, exit.Y, exit.Z, WorldRegistry.UniverseInstanceId);
            }
            else
            {
                player.SetInstanceId(WorldRegistry.UniverseInstanceId);
            }
        }

        registry.RemoveInstance(instanceId);
        logger.LogInformation("Instance {Id} destroyed.", instanceId);
        return true;
    }

    public InstanceWorld? Find(int instanceId) => registry.TryGetInstance(instanceId, out var instance) ? instance : null;

    /// <summary>The next free id. Called under the gate. When the counter reaches the top of the range it starts again at 300000.</summary>
    private int AllocateId()
    {
        while (registry.TryGetInstance(_nextDynamicId, out _))
        {
            _nextDynamicId = NextId(_nextDynamicId);
        }

        var id = _nextDynamicId;
        _nextDynamicId = NextId(id);
        return id;
    }

    private int NextId(int id)
    {
        if (id != int.MaxValue)
        {
            return id + 1;
        }

        logger.LogWarning("More than {Count} dynamic instances have been created; the ids start again at {First}.", int.MaxValue - FirstDynamicId, FirstDynamicId);
        return FirstDynamicId;
    }
}
