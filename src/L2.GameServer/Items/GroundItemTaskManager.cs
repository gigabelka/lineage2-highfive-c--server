#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/taskmanagers/ItemsAutoDestroyTaskManager.java (the removal of a dropped item when its time
// has passed) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Scheduling;
using L2.GameServer.Time;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Items;

/// <summary>
/// Removes the items on the ground whose time has passed, as the reference's <c>ItemsAutoDestroyTaskManager</c> does. The reference schedules one task
/// per item; the port keeps the items and sweeps them once a second, as the corpse task does. An item whose
/// <c>AutoDestroyDroppedItemAfter</c> is zero is not added, and stays until the world ends.
/// </summary>
public sealed class GroundItemTaskManager(IScheduler scheduler, GameTimeTaskManager clock, ILogger<GroundItemTaskManager> logger) : IDisposable
{
    private static readonly TimeSpan Period = TimeSpan.FromMilliseconds(1000);

    private readonly object _gate = new();
    private readonly HashSet<GroundItem> _items = [];
    private IScheduledTask? _task;

    /// <summary>The number of items on the ground the sweep runs.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _items.Count;
            }
        }
    }

    /// <summary>Starts the sweep, once a second.</summary>
    public void Start() => _task = scheduler.SchedulePriorityAtFixedRate(Tick, Period, Period);

    /// <summary>Stops the sweep.</summary>
    public void Stop() => _task?.Cancel();

    /// <summary>Stops the sweep.</summary>
    public void Dispose() => Stop();

    /// <summary>Adds an item to the sweep. An item with no destroy tick is not added.</summary>
    internal void Add(GroundItem item)
    {
        if (item.DestroyTick is null)
        {
            return;
        }

        lock (_gate)
        {
            _items.Add(item);
        }
    }

    /// <summary>Takes an item off the sweep, when it is picked up or leaves the world for another reason.</summary>
    internal void Remove(GroundItem item)
    {
        lock (_gate)
        {
            _items.Remove(item);
        }
    }

    /// <summary>Runs once: every item whose time has passed leaves the world.</summary>
    internal void Tick()
    {
        GroundItem[] items;
        lock (_gate)
        {
            items = [.. _items];
        }

        var now = clock.GameTicks;
        foreach (var item in items)
        {
            try
            {
                if (item.DestroyTick is { } destroyTick && now >= destroyTick)
                {
                    item.DecayMe();
                }
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "The removal of the dropped item {Name} ({ObjectId}) failed at game tick {Tick}; the others go on.", item.Name, item.ObjectId, now);
            }
        }
    }
}
