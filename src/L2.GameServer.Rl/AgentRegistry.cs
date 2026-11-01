#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/rl/AgentRegistry.java (the object id to agent lookup) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Collections.Concurrent;

namespace L2.GameServer.Rl;

/// <summary>Object id to agent lookup, shared by the service, the action executor and the event collector.</summary>
public sealed class AgentRegistry
{
    private readonly ConcurrentDictionary<int, AgentState> _agents = new();

    /// <summary>The number of registered agents.</summary>
    public int Count => _agents.Count;

    public void Add(AgentState agent) => _agents[agent.ObjectId] = agent;

    /// <summary>The agent with the object id, or null when it is not an agent.</summary>
    public AgentState? Get(int objectId) => _agents.GetValueOrDefault(objectId);

    /// <summary>Removes the agent with the object id, and returns it, or null when it was not registered.</summary>
    public AgentState? Remove(int objectId) => _agents.TryRemove(objectId, out var agent) ? agent : null;

    /// <summary>Whether the object id belongs to an agent.</summary>
    public bool Contains(int objectId) => _agents.ContainsKey(objectId);

    /// <summary>A snapshot of the registered agents. The list is taken at the call, so an agent added later is not in it.</summary>
    public IReadOnlyList<AgentState> Snapshot() => [.. _agents.Values];
}
