#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/rl/EpisodeManager.java (the private instances of the episodes, the monsters the bridge spawns into them, and the return of an agent to its home point) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Collections.Concurrent;
using L2.Commons.Util;
using L2.GameServer.Actors;
using L2.GameServer.Instances;
using L2.GameServer.Sandbox;
using L2.GameServer.World;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Rl;

/// <summary>
/// Owns the private instances the episodes run in, and the monsters the bridge spawned. A monster is tracked by its object id, so that the event log can tell
/// a monster of the bridge from a monster of the world, and so that a despawn has something to remove. A monster that has left the world, by its corpse's
/// decay or with its instance, is dropped from the tracking, so the count is the monsters that are in the world.
/// </summary>
public sealed class EpisodeManager(
    IInstanceManager instances,
    SandboxSpawner spawner,
    WorldRegistry world,
    AgentRegistry agents,
    RlBridgeConfig config,
    ILogger<EpisodeManager> logger)
{
    private readonly ConcurrentDictionary<int, Attackable> _npcs = new();

    /// <summary>The number of monsters the bridge has spawned that are still in the world.</summary>
    public int TrackedNpcCount
    {
        get
        {
            PruneNpcs();
            return _npcs.Count;
        }
    }

    /// <summary>Whether the object id is a monster the bridge spawned and that is still in the world.</summary>
    public bool IsTrackedNpc(int objectId) => _npcs.ContainsKey(objectId);

    /// <summary>Whether a dynamic instance with the id exists. The shared world (0) is not an instance here.</summary>
    public bool InstanceExists(int instanceId) => instanceId > WorldRegistry.UniverseInstanceId && instances.Find(instanceId) is not null;

    /// <summary>
    /// Creates a private instance for an episode. The instance is not destroyed when its last occupant leaves, because the trainer reuses it between steps; its
    /// exit is the point the occupants are sent to when it is destroyed.
    /// </summary>
    /// <returns>The id of the new instance.</returns>
    public int CreateInstance(int x, int y, int z, bool pvp)
    {
        var id = instances.CreateInstance(pvp, new Location(x, y, z));
        logger.LogInformation("RlBridge: created instance {Id}.", id);
        return id;
    }

    /// <summary>
    /// Destroys an instance. The instance moves its occupants to its exit and decays its monsters; each agent that lived in it is then returned to its home
    /// point in the shared world, with its events cleared.
    /// </summary>
    /// <returns>Whether an instance was destroyed.</returns>
    public bool DestroyInstance(int instanceId)
    {
        if (instanceId <= WorldRegistry.UniverseInstanceId || instances.Find(instanceId) is null)
        {
            return false;
        }

        instances.DestroyInstance(instanceId);
        foreach (var agent in agents.Snapshot())
        {
            if (agent.InstanceId != instanceId)
            {
                continue;
            }

            agent.ClearEvents();
            TeleportHome(agent, WorldRegistry.UniverseInstanceId);
        }

        PruneNpcs();
        logger.LogInformation("RlBridge: destroyed instance {Id}.", instanceId);
        return true;
    }

    /// <summary>
    /// Spawns a monster the bridge owns. A monster that is named an aggro target attacks it at once, even when its template is not aggressive, as the
    /// datapack's scripts do with one point of hate.
    /// </summary>
    /// <returns>The object id of the monster, or 0 when the spawn was refused: an unknown template, a type the sandbox does not spawn, or an instance that
    /// does not exist.</returns>
    public int SpawnNpc(int npcId, int x, int y, int z, int heading, int instanceId, int aggroObjectId)
    {
        if (instanceId > WorldRegistry.UniverseInstanceId && instances.Find(instanceId) is null)
        {
            logger.LogWarning("RlBridge: could not spawn NPC {NpcId}; instance {InstanceId} does not exist.", npcId, instanceId);
            return 0;
        }

        Attackable npc;
        try
        {
            npc = spawner.Spawn(npcId, x, y, z, instanceId, heading);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            logger.LogWarning("RlBridge: could not spawn NPC {NpcId}: {Reason}", npcId, exception.Message);
            return 0;
        }

        _npcs[npc.ObjectId] = npc;
        if (aggroObjectId > 0 && world.FindPlayer(aggroObjectId) is { } target)
        {
            npc.Ai.OnAggression(target, 1);
        }

        return npc.ObjectId;
    }

    /// <summary>Removes a monster the bridge spawned from the world.</summary>
    /// <returns>Whether the monster was tracked, and so was removed.</returns>
    public bool DespawnNpc(int objectId)
    {
        if (!_npcs.TryRemove(objectId, out var npc))
        {
            return false;
        }

        npc.DecayMe();
        return true;
    }

    /// <summary>Removes every monster the bridge spawned. Used when the bridge stops.</summary>
    public void DespawnAll()
    {
        foreach (var objectId in _npcs.Keys)
        {
            if (_npcs.TryRemove(objectId, out var npc))
            {
                npc.DecayMe();
            }
        }
    }

    /// <summary>
    /// Moves an agent to a point of an instance, which is its home point scattered by the configured offset, so that a group of agents does not stand on
    /// one spot. The agent's fight is abandoned first: its target, its attack, its cast, its walk and its intention.
    /// </summary>
    public void TeleportHome(AgentState agent, int instanceId)
    {
        var player = agent.Player;
        player.Target = null;
        player.AbortAttack();
        player.AbortCast();
        player.StopMove();
        player.Ai.SetIntentionIdle();

        var scatter = config.HomeScatter;
        player.SetInstanceId(instanceId);
        player.SetXyz(agent.HomeX + Rnd.Get(-scatter, scatter + 1), agent.HomeY + Rnd.Get(-scatter, scatter + 1), agent.HomeZ);
        player.SetHeading(agent.HomeHeading);
        agent.InstanceId = instanceId;
    }

    /// <summary>Drops the monsters that are no longer in the world from the tracking.</summary>
    private void PruneNpcs()
    {
        foreach (var (objectId, npc) in _npcs)
        {
            if (!npc.IsSpawned)
            {
                _npcs.TryRemove(objectId, out _);
            }
        }
    }
}
