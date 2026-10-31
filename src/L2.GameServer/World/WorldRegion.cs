#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/WorldRegion.java (the activation and the visible set) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Scheduling;
using L2.GameServer.Actors;

namespace L2.GameServer.World;

/// <summary>
/// One cell of the region grid. It holds the objects that stand in it, and it is active when a playable object is near it. An
/// inactive region is still part of the grid; the difference is that the AI of its objects is switched off.
/// </summary>
/// <remarks>
/// A region becomes active at once when a playable object enters it, but its neighbours are turned on only after
/// <see cref="WorldConfig.NeighborTurnOnTime"/>, so that a character who passes through a region does not wake the whole area.
/// The neighbours are turned off after <see cref="WorldConfig.NeighborTurnOffTime"/>, and only when no playable object stands
/// near them. Both timers are cancelled by the opposite event, as in the reference.
/// </remarks>
public sealed class WorldRegion
{
    private readonly WorldRegionGrid _grid;
    private readonly object _gate = new();
    private readonly HashSet<WorldObject> _visible = [];
    private WorldRegion[]? _surrounding;
    private bool _active;
    private IScheduledTask? _neighborsTask;

    internal WorldRegion(WorldRegionGrid grid, int indexX, int indexY, int indexZ)
    {
        _grid = grid;
        IndexX = indexX;
        IndexY = indexY;
        IndexZ = indexZ;
        _active = grid.Config.GridsAlwaysOn;
    }

    public int IndexX { get; }

    public int IndexY { get; }

    public int IndexZ { get; }

    public bool IsActive
    {
        get
        {
            lock (_gate)
            {
                return _active;
            }
        }
    }

    /// <summary>This region and its neighbours on every axis: 27 regions in the middle of the map, fewer at its edges. This region comes first.</summary>
    internal WorldRegion[] Surrounding
    {
        get
        {
            lock (_gate)
            {
                return _surrounding ??= _grid.CreateSurrounding(this);
            }
        }
    }

    /// <summary>A copy of the objects standing in this region, so that callers can act on them without holding the region.</summary>
    public WorldObject[] Snapshot()
    {
        lock (_gate)
        {
            return [.. _visible];
        }
    }

    internal void AddVisibleObject(WorldObject obj)
    {
        bool activate;
        lock (_gate)
        {
            _visible.Add(obj);
            activate = obj is Playable && !_active && !_grid.Config.GridsAlwaysOn;
        }

        if (activate)
        {
            StartActivation();
        }
    }

    internal void RemoveVisibleObject(WorldObject obj)
    {
        bool deactivate;
        lock (_gate)
        {
            if (!_visible.Remove(obj))
            {
                return;
            }

            deactivate = obj is Playable && !_grid.Config.GridsAlwaysOn;
        }

        // The neighbourhood is checked outside this region's lock: each region takes its neighbours' locks, and holding two at once could deadlock.
        if (deactivate && AreNeighborsEmpty())
        {
            StartDeactivation();
        }
    }

    /// <summary>Turns this region and its neighbours on or off, and switches the AI of the objects inside as the reference does.</summary>
    internal void SetActive(bool value)
    {
        lock (_gate)
        {
            if (_active == value)
            {
                return;
            }

            _active = value;
        }

        foreach (var obj in Snapshot())
        {
            obj.OnRegionActivityChanged(value);
        }
    }

    private bool AreNeighborsEmpty()
    {
        foreach (var neighbor in Surrounding)
        {
            if (!neighbor.IsActive)
            {
                continue;
            }

            foreach (var obj in neighbor.Snapshot())
            {
                if (obj is Playable)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private void StartActivation()
    {
        SetActive(true);
        lock (_gate)
        {
            _neighborsTask?.Cancel();
            _neighborsTask = _grid.Scheduler.Schedule(ActivateNeighbors, _grid.Config.NeighborTurnOnTime);
        }
    }

    private void StartDeactivation()
    {
        lock (_gate)
        {
            _neighborsTask?.Cancel();
            _neighborsTask = _grid.Scheduler.Schedule(DeactivateNeighbors, _grid.Config.NeighborTurnOffTime);
        }
    }

    private void ActivateNeighbors()
    {
        foreach (var neighbor in Surrounding)
        {
            neighbor.SetActive(true);
        }
    }

    private void DeactivateNeighbors()
    {
        foreach (var neighbor in Surrounding)
        {
            if (neighbor.AreNeighborsEmpty())
            {
                neighbor.SetActive(false);
            }
        }
    }
}
