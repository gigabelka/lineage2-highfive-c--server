#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/ai/PlayerAI.java (the thinking of a character, which the reference runs when the character's last action ends) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Scheduling;
using L2.GameServer.Actors;
using L2.GameServer.Time;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.AI;

/// <summary>
/// Thinks for every character that is driven without a client, once per game tick. The reference runs the thinking of a character when its last action
/// ends; the port has no such event, so the task asks each character every tick, and an attack that has ended is struck again on the tick it ends.
/// </summary>
public sealed class PlayerAiTaskManager(IScheduler scheduler, ILogger<PlayerAiTaskManager> logger) : IDisposable
{
    private static readonly TimeSpan Period = TimeSpan.FromMilliseconds(GameTimeTaskManager.MillisInTick);
    private readonly object _gate = new();
    private readonly HashSet<Player> _players = [];
    private IScheduledTask? _task;

    /// <summary>The number of characters the task thinks for.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _players.Count;
            }
        }
    }

    /// <summary>Starts the task at the game tick.</summary>
    public void Start() => _task = scheduler.SchedulePriorityAtFixedRate(Tick, Period, Period);

    /// <summary>Stops the task.</summary>
    public void Stop() => _task?.Cancel();

    /// <summary>Stops the task.</summary>
    public void Dispose() => Stop();

    /// <summary>Adds a character to the task, when it enters the world under the bridge's control.</summary>
    public void Add(Player player)
    {
        lock (_gate)
        {
            _players.Add(player);
        }
    }

    /// <summary>Takes a character off the task, when it leaves the world or the bridge gives it up.</summary>
    public void Remove(Player player)
    {
        lock (_gate)
        {
            _players.Remove(player);
        }
    }

    /// <summary>
    /// Thinks once for each character that is alive and in the world. A character that fails is logged, and the others go on.
    /// </summary>
    internal void Tick()
    {
        Player[] players;
        lock (_gate)
        {
            players = [.. _players];
        }

        foreach (var player in players)
        {
            try
            {
                if (!player.IsDead && player.IsSpawned)
                {
                    player.Ai.Think();
                }
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "The thinking of {Name} ({ObjectId}) failed; the others go on.", player.Name, player.ObjectId);
            }
        }
    }
}
