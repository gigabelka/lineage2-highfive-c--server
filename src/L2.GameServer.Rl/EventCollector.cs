#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/rl/EventCollector.java (the copy of the damage and death events that involve an agent or a monster of the bridge into the queues of the agents) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.World;
using L2Env.V1;

namespace L2.GameServer.Rl;

/// <summary>
/// Listens to the notices of the whole world, and copies the damage and the deaths that involve an agent or a monster of the bridge into the queues of the
/// agents taking part. Unrelated fights never reach the trainer. An event is queued once for each agent in it, so an agent that dealt and took damage in
/// one hit gets it from its attacker side and its target side.
/// </summary>
/// <remarks>
/// The port reports the damage of physical attacks, which is the reference's notice too; the damage of a skill's effects is not reported, as the port has no
/// notice for it. The notices are raised on the tick that lands the hit, so an event can arrive one tick after the action that caused it.
/// </remarks>
public sealed class EventCollector(WorldNotices notices, AgentRegistry agents, EpisodeManager episodes, TimeProvider time)
{
    private readonly object _gate = new();
    private bool _listening;

    /// <summary>Starts listening to the notices of the world. Calling it again changes nothing.</summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_listening)
            {
                return;
            }

            notices.DamageDealt += OnDamage;
            notices.CreatureDied += OnDeath;
            _listening = true;
        }
    }

    /// <summary>Stops listening. Events that are already queued stay in the agents' queues.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            if (!_listening)
            {
                return;
            }

            notices.DamageDealt -= OnDamage;
            notices.CreatureDied -= OnDeath;
            _listening = false;
        }
    }

    private void OnDamage(DamageNotice notice)
    {
        if (!IsRelevant(notice.Attacker) && !IsRelevant(notice.Target))
        {
            return;
        }

        var evt = new Event
        {
            Kind = EventKind.DamageReceived,
            AttackerObjectId = notice.Attacker.ObjectId,
            TargetObjectId = notice.Target.ObjectId,
            Damage = notice.Damage,
            Critical = notice.Critical,
            DamageOverTime = notice.DamageOverTime,
            TimeMs = Now(),
        };
        Deliver(notice.Attacker, notice.Target, evt);
    }

    private void OnDeath(DeathNotice notice)
    {
        if (!IsRelevant(notice.Killer) && !IsRelevant(notice.Target))
        {
            return;
        }

        var evt = new Event
        {
            Kind = EventKind.CreatureDeath,
            AttackerObjectId = notice.Killer?.ObjectId ?? 0,
            TargetObjectId = notice.Target.ObjectId,
            TimeMs = Now(),
        };
        Deliver(notice.Killer, notice.Target, evt);
    }

    /// <summary>An event is of interest when one side of it is an agent or a monster the bridge spawned.</summary>
    private bool IsRelevant(Creature? creature) =>
        creature is not null && (agents.Contains(creature.ObjectId) || episodes.IsTrackedNpc(creature.ObjectId));

    /// <summary>Queues the event on each agent in it: the attacker's and the target's, once when they are the same creature.</summary>
    private void Deliver(Creature? attacker, Creature target, Event evt)
    {
        QueueFor(attacker, evt);
        if (!ReferenceEquals(attacker, target))
        {
            QueueFor(target, evt);
        }
    }

    private void QueueFor(Creature? creature, Event evt)
    {
        if (creature is not null)
        {
            agents.Get(creature.ObjectId)?.AddEvent(evt);
        }
    }

    private long Now() => time.GetUtcNow().ToUnixTimeMilliseconds();
}
