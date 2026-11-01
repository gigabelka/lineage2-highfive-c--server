#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/rl/AgentState.java (what the bridge remembers about one agent between calls) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Collections.Concurrent;
using L2.GameServer.Actors;
using L2Env.V1;

namespace L2.GameServer.Rl;

/// <summary>
/// Everything the bridge remembers about one agent between calls: the character itself, the point it is reset to, the instance it belongs to, the number of
/// actions it had refused since the last reset, and the events collected since the last step.
/// </summary>
public sealed class AgentState(Player player, int homeX, int homeY, int homeZ, int homeHeading, int instanceId)
{
    private readonly ConcurrentQueue<Event> _events = new();
    private volatile int _instanceId = instanceId;
    private int _actionsFailed;

    /// <summary>The character the agent drives.</summary>
    public Player Player { get; } = player;

    /// <summary>The object id of the character, which is also the agent id the trainer uses.</summary>
    public int ObjectId => Player.ObjectId;

    public int HomeX { get; } = homeX;

    public int HomeY { get; } = homeY;

    public int HomeZ { get; } = homeZ;

    public int HomeHeading { get; } = homeHeading;

    /// <summary>
    /// The grants that are kept on the agent: its consumables and its automatic shots. Each load and each reset tops them up, because they are not stored with
    /// the character; the rest of the grants are handed out once, at creation.
    /// </summary>
    public IReadOnlyList<ItemGrant> Supplies { get; set; } = [];

    /// <summary>The instance the agent is in, 0 for the shared world. A reset moves the agent back here when the instance still exists.</summary>
    public int InstanceId
    {
        get => _instanceId;
        set => _instanceId = value;
    }

    /// <summary>The number of actions that were refused since the last reset.</summary>
    public int ActionsFailed => _actionsFailed;

    /// <summary>Counts one refused action.</summary>
    public void AddActionFailed() => Interlocked.Increment(ref _actionsFailed);

    /// <summary>Queues an event for the next step that collects this agent.</summary>
    public void AddEvent(Event evt) => _events.Enqueue(evt);

    /// <summary>Removes every event collected so far and appends it to <paramref name="target"/>.</summary>
    public void DrainEvents(List<Event> target)
    {
        while (_events.TryDequeue(out var evt))
        {
            target.Add(evt);
        }
    }

    /// <summary>Drops every queued event, as a reset does.</summary>
    public void ClearEvents()
    {
        while (_events.TryDequeue(out _))
        {
        }
    }

    /// <summary>Restores the counters that a reset clears.</summary>
    public void ClearCounters() => Interlocked.Exchange(ref _actionsFailed, 0);
}
