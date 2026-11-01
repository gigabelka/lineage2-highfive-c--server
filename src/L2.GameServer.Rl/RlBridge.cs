#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/rl/RlBridge.java and L2EnvService.java (the work the bridge does for each call of the contract: the agents, the episodes, the steps, the statistics and the parties) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Ids;
using L2.Commons.Scheduling;
using L2.GameServer.Actors;
using L2.GameServer.Groups;
using L2.GameServer.World;
using L2Env.V1;

namespace L2.GameServer.Rl;

/// <summary>
/// The bridge's work, one method for each call of the contract. The gRPC service only receives a call, runs the method on the world's side and sends the
/// answer; every method here is the bridge's own logic, and runs on the thread the service gives it.
/// </summary>
/// <remarks>
/// <see cref="Shutdown"/> removes the agents and the monsters the bridge owns, and it runs while the world and the database are still up: the host stops the
/// service first, then this, and only then the database.
/// </remarks>
public sealed class RlBridge(
    AgentRegistry agents,
    EpisodeManager episodes,
    AgentFactory factory,
    EventCollector collector,
    ObservationBuilder observer,
    ActionExecutor actions,
    WorldRegistry world,
    IScheduler scheduler,
    Func<IdAllocator?> objectIds,
    TimeProvider time)
{
    /// <summary>The version the bridge reports in its ping. The Python side reads it.</summary>
    public const string Version = "1.0";

    /// <summary>Starts listening to the world's events.</summary>
    public void Start() => collector.Start();

    /// <summary>
    /// Stops listening, removes every agent (saving each one), and despawns every monster the bridge spawned. A monster of the world is not touched.
    /// </summary>
    public void Shutdown()
    {
        collector.Stop();
        foreach (var agent in agents.Snapshot())
        {
            factory.Remove(agent);
        }

        episodes.DespawnAll();
    }

    /// <summary>The liveness answer: the server's time, the bridge's version and the number of agents.</summary>
    public PingResponse Ping() => new()
    {
        ServerTimeMs = time.GetUtcNow().ToUnixTimeMilliseconds(),
        Version = Version,
        Agents = agents.Count,
    };

    /// <summary>Loads or creates the character, puts it into the world, and answers with its first observation.</summary>
    public CreateAgentResponse CreateAgent(CreateAgentRequest request)
    {
        var agent = factory.CreateOrLoad(request);
        return new CreateAgentResponse { AgentId = agent.ObjectId, Obs = observer.Build(agent) };
    }

    /// <summary>Removes the named agents, or every agent when none is named.</summary>
    /// <returns>The number of agents removed.</returns>
    public RemoveAgentResponse RemoveAgents(IReadOnlyList<int> agentIds)
    {
        var removed = 0;
        foreach (var agent in Resolve(agentIds))
        {
            factory.Remove(agent);
            removed++;
        }

        return new RemoveAgentResponse { Removed = removed };
    }

    public CreateInstanceResponse CreateInstance(CreateInstanceRequest request) => new()
    {
        InstanceId = episodes.CreateInstance(request.X, request.Y, request.Z, request.Pvp),
    };

    public DestroyInstanceResponse DestroyInstance(DestroyInstanceRequest request) => new()
    {
        Destroyed = episodes.DestroyInstance(request.InstanceId) ? 1 : 0,
    };

    public SpawnNpcResponse SpawnNpc(SpawnNpcRequest request) => new()
    {
        ObjectId = episodes.SpawnNpc(request.NpcId, request.X, request.Y, request.Z, request.Heading, request.InstanceId, request.AggroObjectId),
    };

    /// <summary>Despawns the named monsters, which must be the bridge's own. A name of a monster of the world is not removed.</summary>
    public DespawnNpcResponse DespawnNpc(IReadOnlyList<int> objectIds)
    {
        var removed = 0;
        foreach (var objectId in objectIds)
        {
            if (episodes.DespawnNpc(objectId))
            {
                removed++;
            }
        }

        return new DespawnNpcResponse { Removed = removed };
    }

    /// <summary>
    /// Resets the named agents, or every agent when none is named: a dead one is revived, its effects are stripped (only the debuffs with
    /// <paramref name="keepBuffs"/>), its consumables are topped up, its skills are ready, its vitals are full, its events and counters are cleared, and it goes home.
    /// </summary>
    public ResetResponse Reset(IReadOnlyList<int> agentIds, bool keepBuffs)
    {
        var response = new ResetResponse();
        foreach (var agent in Resolve(agentIds))
        {
            ResetAgent(agent, keepBuffs);
            response.Obs.Add(observer.Build(agent));
        }

        return response;
    }

    /// <summary>
    /// Applies a batch of actions, lets the world run for the tick, and answers with every agent's observation and the events they collected. The actions
    /// first accept the resurrections the agents were offered, since an agent has no client to accept one.
    /// </summary>
    public void ApplyActions(IEnumerable<AgentAction> batch)
    {
        AcceptRevives();
        foreach (var action in batch)
        {
            var agent = agents.Get(action.AgentId);
            if (agent is not null)
            {
                actions.Execute(agent, action);
            }
        }
    }

    /// <summary>The observations of every agent and the events they collected, which are removed from their queues.</summary>
    public StepResponse CollectStep()
    {
        var response = new StepResponse();
        var events = new List<Event>();
        foreach (var agent in agents.Snapshot())
        {
            response.Obs.Add(observer.Build(agent));
            agent.DrainEvents(events);
        }

        response.Events.AddRange(events);
        return response;
    }

    /// <summary>The leak counters: the free object ids, the objects of the world, the agents and the monsters the bridge tracks.</summary>
    public StatsResponse Stats() => new()
    {
        AvailableIds = objectIds()?.FreeCount ?? 0,
        WorldObjects = world.ObjectCount,
        Agents = agents.Count,
        TrackedNpcs = episodes.TrackedNpcCount,
    };

    /// <summary>
    /// Puts the named agents into one party, the first one leading. Every one of them leaves its old party first. Fewer than two known agents form no party,
    /// and an empty list names none rather than every agent.
    /// </summary>
    /// <returns>The size of the new party, or 0 when none was formed.</returns>
    public FormPartyResponse FormParty(IReadOnlyList<int> agentIds)
    {
        if (agentIds.Count == 0)
        {
            return new FormPartyResponse { Size = 0 };
        }

        var members = agentIds.Select(id => agents.Get(id)?.Player).OfType<Player>().Distinct().ToList();
        if (members.Count < 2)
        {
            return new FormPartyResponse { Size = 0 };
        }

        foreach (var member in members.Where(member => member.IsInParty))
        {
            member.Party?.RemoveMember(member, PartyLeaveReason.Left);
        }

        var party = new Party(members[0], PartyDistributionType.FindersKeepers, world.Parties, scheduler);
        for (var i = 1; i < members.Count; i++)
        {
            party.AddMember(members[i]);
        }

        return new FormPartyResponse { Size = party.MemberCount };
    }

    /// <summary>
    /// Returns an agent to the state a fresh episode starts from. The agent's own skill delays and effects are cleared here, not on the world's side, so the
    /// episode does not inherit a long cooldown from the one before.
    /// </summary>
    private void ResetAgent(AgentState agent, bool keepBuffs)
    {
        var player = agent.Player;
        if (player.IsDead)
        {
            player.Revive(1, 1, 1);
        }

        if (keepBuffs)
        {
            player.Effects.StopAllDebuffs();
        }
        else
        {
            player.Effects.StopAllEffectsExceptThoseThatLastThroughDeath();
        }

        factory.Resupply(agent);
        player.ResetSkillReuse();
        player.CurrentHp = player.MaxHp;
        player.CurrentMp = player.MaxMp;
        player.CurrentCp = player.MaxCp;
        agent.ClearEvents();
        agent.ClearCounters();

        // The instance may have been destroyed behind the bridge's back, in which case the agent is sent to the shared world.
        var instanceId = episodes.InstanceExists(agent.InstanceId) ? agent.InstanceId : WorldRegistry.UniverseInstanceId;
        episodes.TeleportHome(agent, instanceId);
    }

    /// <summary>
    /// Accepts every resurrection offered to a dead agent. A resurrection skill only asks the dead character, and the answer comes from a client; an agent has
    /// none, so without this a healer's resurrection could never bring an agent back.
    /// </summary>
    private void AcceptRevives()
    {
        foreach (var agent in agents.Snapshot())
        {
            if (agent.Player.IsDead && agent.Player.IsReviveRequested)
            {
                agent.Player.AcceptRevive();
            }
        }
    }

    /// <summary>The agents named, or every agent when no id is named. An id that is not an agent is skipped.</summary>
    private IEnumerable<AgentState> Resolve(IReadOnlyList<int> agentIds)
    {
        if (agentIds.Count == 0)
        {
            return agents.Snapshot();
        }

        return agentIds.Distinct().Select(agents.Get).OfType<AgentState>().ToList();
    }
}
