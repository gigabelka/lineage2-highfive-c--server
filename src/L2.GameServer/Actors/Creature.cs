#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Creature.java (the movement: moveToLocation, updatePosition, stopMove and the heading, without geodata) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Movement;
using L2.GameServer.Time;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// The base of everything that can be affected by effects, fight, or move. Stats, effects, skills and AI come in later milestones.
/// The movement is here: a creature walks in a straight line at its move speed, one step per game tick, and arrives when the distance
/// is covered.
/// </summary>
/// <remarks>
/// Without geodata there is no path-finding. The reference's branches for geodata, doors, fences, water, flying and vehicles are not
/// ported: in this port every straight line is passable. Path-finding comes with the geodata in a later step, and the movement code is
/// written so that a path can replace the straight line. A move that arrives is cleared at once; the reference keeps it until the
/// next move, so its <c>isMoving</c> stays true after arrival.
/// </remarks>
public abstract class Creature(WorldRegistry registry, int objectId, string name) : WorldObject(registry, objectId, name)
{
    /// <summary>The heading unit of the client: 65536 units per turn.</summary>
    private const double HeadingPerDegree = 182.044444444;

    private const double DegreesPerRadian = 57.29577951308232;

    /// <summary>The ticks in one second, as a double for the speed arithmetic.</summary>
    private const double TicksPerSecond = GameTimeTaskManager.TicksPerSecond;

    /// <summary>The height change, in units, that stops a creature which must stay on the ground.</summary>
    private const int GroundJumpHeight = 300;

    private readonly object _moveGate = new();
    private MoveData? _move;

    /// <summary>Units per second. Stats set it from M5 on; until then the class that owns the creature sets it.</summary>
    public double MoveSpeed { get; set; }

    /// <summary>
    /// Half the width of the body. It is subtracted from the distance when the arrival is checked. The templates set it in M4.
    /// </summary>
    public double CollisionRadius { get; set; }

    /// <summary>
    /// The maximum and the current HP, MP and CP. The maxima are derived by the stats of M5; until then the owner sets them from the datapack and the
    /// record, and a current value is set as the record gives it.
    /// </summary>
    public int MaxHp { get; set; }

    public double CurrentHp { get; set; }

    public int MaxMp { get; set; }

    public double CurrentMp { get; set; }

    public int MaxCp { get; set; }

    public double CurrentCp { get; set; }

    /// <summary>Whether the creature is dead. A dead creature stays where it fell until it is revived.</summary>
    public bool IsDead { get; private set; }

    /// <summary>Raised once when the creature dies. The connection of a player tells its client, and the AI reacts to it from M7 on.</summary>
    public event Action<Creature>? Died;

    /// <summary>
    /// Kills the creature: its current HP is zero, it is dead, and <see cref="Died"/> is raised. A creature that is dead already is not killed again. The
    /// damage that kills it comes with M5.
    /// </summary>
    public void Die()
    {
        if (IsDead)
        {
            return;
        }

        IsDead = true;
        CurrentHp = 0;
        Died?.Invoke(this);
    }

    /// <summary>
    /// Brings a dead creature back to life. Each vital is raised to its share of the maximum when it is below that share, as the reference's
    /// <c>doRevive</c> does, so a share of zero leaves the vital as it is. Returns false, and changes nothing, when the creature is alive.
    /// </summary>
    public bool Revive(double hpShare, double mpShare, double cpShare)
    {
        if (!IsDead)
        {
            return false;
        }

        IsDead = false;
        CurrentHp = Math.Max(CurrentHp, MaxHp * hpShare);
        CurrentMp = Math.Max(CurrentMp, MaxMp * mpShare);
        CurrentCp = Math.Max(CurrentCp, MaxCp * cpShare);
        return true;
    }

    public bool IsMoving
    {
        get
        {
            lock (_moveGate)
            {
                return _move is not null;
            }
        }
    }

    /// <summary>Raised once when a move ends by reaching its destination. The AI reacts to it from M7 on.</summary>
    public event Action<Creature>? Arrived;

    /// <summary>Whether the creature must stay on the ground. Such a creature stops moving when its height changes by more than 300 units in one step.</summary>
    protected virtual bool IsGroundBound => false;

    /// <summary>
    /// Starts a walk to a point. The creature stops <paramref name="offset"/> units short of the point, five units more than asked, as the
    /// reference does, so that it is in range after rounding. Returns false, and changes nothing, when the creature has no speed or is
    /// already in range.
    /// </summary>
    public bool MoveToLocation(int x, int y, int z, int offset = 0)
    {
        lock (_moveGate)
        {
            var speed = MoveSpeed;
            if (speed <= 0)
            {
                return false;
            }

            var dx = (double)(x - X);
            var dy = (double)(y - Y);
            var dz = (double)(z - Z);
            var distance = Math.Sqrt((dx * dx) + (dy * dy));
            double cos;
            double sin;
            var destinationX = x;
            var destinationY = y;

            if (offset > 0 || distance < 1)
            {
                // The height difference is counted against the offset, so that the creature stops in range on another floor too.
                offset = (int)(offset - Math.Abs(dz));
                if (offset < 5)
                {
                    offset = 5;
                }

                if (distance < 1 || distance - offset <= 0)
                {
                    return false;
                }

                sin = dy / distance;
                cos = dx / distance;
                distance -= offset - 5;
                destinationX = X + (int)(distance * cos);
                destinationY = Y + (int)(distance * sin);
            }
            else
            {
                sin = dy / distance;
                cos = dx / distance;
            }

            // A straight line between two points of the map stays inside it, so checking the end point checks the walk.
            if (!WorldGeometry.IsInsideX(destinationX) || !WorldGeometry.IsInsideY(destinationY))
            {
                return false;
            }

            SetHeading(CalculateHeading(cos, sin));
            _move = new MoveData(Registry.Clock.GameTicks, destinationX, destinationY, z);
            Registry.Movement.Register(this);
            return true;
        }
    }

    /// <summary>
    /// Ends the current move where the creature is. When a location is given, the creature is put there with its heading. Nothing is
    /// reported to the AI: the caller decides what the stop means.
    /// </summary>
    public void StopMove(Location? location = null)
    {
        lock (_moveGate)
        {
            _move = null;
        }

        Registry.Movement.Unregister(this);
        if (location is { } at)
        {
            SetXyz(at.X, at.Y, at.Z);
            SetHeading(at.Heading);
        }
    }

    /// <summary>
    /// Moves the creature for one game tick. Returns true when the move has ended: the creature has arrived, its move was cleared, or it
    /// is no longer in the world. The movement task then unregisters it and raises <see cref="Arrived"/> when it arrived.
    /// </summary>
    internal bool UpdatePosition()
    {
        lock (_moveGate)
        {
            if (!IsSpawned)
            {
                _move = null;
                return true;
            }

            var move = _move;
            if (move is null)
            {
                return true;
            }

            if (!move.Started)
            {
                move.Timestamp = move.StartTime;
                move.XAccurate = X;
                move.YAccurate = Y;
                move.Started = true;
            }

            var ticks = Registry.Clock.GameTicks;
            if (move.Timestamp == ticks)
            {
                return false;
            }

            var previousZ = Z;
            var dx = move.DestinationX - move.XAccurate;
            var dy = move.DestinationY - move.YAccurate;
            var dz = move.DestinationZ - previousZ;

            // The horizontal distance is used alone when the creature is close and the height gap is only a step: the client's
            // height is not the server's, and a step must not stall the walk.
            var delta = (dx * dx) + (dy * dy);
            if (delta < 10000 && dz * dz > 2500)
            {
                delta = Math.Sqrt(delta);
            }
            else
            {
                delta = Math.Sqrt(delta + (dz * dz));
            }

            delta = Math.Max(0.00001, delta - CollisionRadius);
            var distFraction = double.MaxValue;
            if (delta > 1)
            {
                var distPassed = MoveSpeed * (ticks - move.Timestamp) / TicksPerSecond;
                distFraction = distPassed / delta;
            }

            if (distFraction > 1)
            {
                SetXyz(move.DestinationX, move.DestinationY, move.DestinationZ);
                _move = null;
                return true;
            }

            var newZ = previousZ + (int)((dz * distFraction) + 0.5);
            move.XAccurate += dx * distFraction;
            move.YAccurate += dy * distFraction;
            if (IsGroundBound && Math.Abs(newZ - previousZ) > GroundJumpHeight)
            {
                // The reference sends the creature back to its spawn here; spawns come in M7.
                _move = null;
                return true;
            }

            SetXyz((int)move.XAccurate, (int)move.YAccurate, newZ);
            move.Timestamp = ticks;
            return false;
        }
    }

    internal void RaiseArrived() => Arrived?.Invoke(this);

    /// <summary>The heading of a direction, in the client's units. It is the reference's <c>calculateHeadingFrom</c>.</summary>
    private static int CalculateHeading(double cos, double sin)
    {
        var angle = Math.Atan2(sin, cos) * DegreesPerRadian;
        if (angle < 0)
        {
            angle += 360;
        }

        return (int)(angle * HeadingPerDegree);
    }
}
