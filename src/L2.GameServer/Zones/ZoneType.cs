#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/ZoneType.java (the parameters, the membership of the creatures, the test of a creature against the zone, and the enter and exit hooks) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using L2.GameServer.Actors;
using L2.GameServer.World;

namespace L2.GameServer.Zones;

/// <summary>Which creatures a zone acts on, as the datapack's <c>targetClass</c> names them.</summary>
public enum ZoneTarget
{
    /// <summary>Every creature.</summary>
    Creature,

    /// <summary>A character or a summon. The damage and the effect zones act on these by default.</summary>
    Playable,

    /// <summary>An NPC.</summary>
    Npc,

    /// <summary>A character.</summary>
    Player,
}

/// <summary>
/// A zone of the world: a shape, the creatures inside it, and what happens to a creature when it enters or leaves. The creatures are revalidated by the
/// region index when they move or spawn (see <see cref="ZoneManager"/>), so the set of creatures inside is always the set whose position is in the shape.
/// </summary>
/// <remarks>
/// The reference's parameters that tie a zone to a character's race and class are not read: no zone in the datapack names them. A parameter the zone does
/// not know is reported by the loader and ignored. The instance template of a zone is compared with the instance a creature is in, and the port has no
/// instance templates, so a zone that names one applies in the shared world only.
/// </remarks>
public abstract class ZoneType(int id, ZoneForm form)
{
    private readonly Dictionary<int, Creature> _inside = [];

    /// <summary>The id of the zone, as the datapack gives it.</summary>
    public int Id { get; } = id;

    /// <summary>The shape of the zone.</summary>
    public ZoneForm Form { get; } = form;

    /// <summary>The name of the zone, which is empty for a zone the datapack leaves unnamed.</summary>
    public string? Name { get; set; }

    /// <summary>The kinds of creature the zone acts on.</summary>
    public ZoneTarget Target { get; private set; } = ZoneTarget.Creature;

    /// <summary>The lowest level a creature must have to be affected.</summary>
    public int MinLevel { get; private set; }

    /// <summary>The highest level a creature may have to be affected.</summary>
    public int MaxLevel { get; private set; } = 0xFF;

    /// <summary>The instance template the zone is for, or -1 when it is for no template.</summary>
    public int InstanceTemplateId { get; private set; } = -1;

    /// <summary>Whether a shop may be opened in the zone. A zone that forbids it sets the no-store flag on its creatures.</summary>
    public bool AllowStore { get; private set; } = true;

    /// <summary>Whether the zone acts. A disabled zone has no creatures inside and affects nothing.</summary>
    public bool Enabled { get; private set; } = true;

    /// <summary>The creatures inside the zone, as a snapshot.</summary>
    public IReadOnlyList<Creature> CharactersInside => [.. _inside.Values];

    /// <summary>Whether the creature is inside the zone now.</summary>
    public bool IsCharacterInside(Creature creature) => _inside.ContainsKey(creature.ObjectId);

    /// <summary>
    /// Sets one parameter of the zone from the data's <c>stat</c> element. The base zone reads the level range, the target, the store flag, the default state and
    /// the instance template; a subclass reads its own, and calls the base for the rest. Returns false for a name that neither reads.
    /// </summary>
    public virtual bool SetParameter(string name, string value)
    {
        switch (name)
        {
            case "affectedLvlMin":
                MinLevel = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            case "affectedLvlMax":
                MaxLevel = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            case "targetClass":
                Target = Enum.Parse<ZoneTarget>(value);
                return true;
            case "allowStore":
                AllowStore = bool.Parse(value);
                return true;
            case "default_enabled":
                Enabled = bool.Parse(value);
                return true;
            case "instanceId":
                InstanceTemplateId = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Sets the target of the zone in code, for a zone whose data does not name one.</summary>
    protected void SetTarget(ZoneTarget target) => Target = target;

    /// <summary>Whether the creature is inside the shape of the zone.</summary>
    internal bool IsInsideShape(Creature creature) => Form.IsInside(creature.X, creature.Y, creature.Z);

    /// <summary>
    /// Checks one creature against the zone: it enters when it is inside the shape and affected, and it leaves when it is outside. A creature that is inside
    /// but not affected is left as it is, as the reference leaves it.
    /// </summary>
    internal void RevalidateInZone(Creature creature)
    {
        if (!IsInsideShape(creature))
        {
            RemoveCharacter(creature);
            return;
        }

        if (!IsAffected(creature) || !_inside.TryAdd(creature.ObjectId, creature))
        {
            return;
        }

        creature.EnterZone(this);
        OnEnter(creature);
    }

    /// <summary>Takes a creature out of the zone, and runs its exit hook, when it was inside.</summary>
    internal void RemoveCharacter(Creature creature)
    {
        if (!_inside.Remove(creature.ObjectId))
        {
            return;
        }

        creature.LeaveZone(this);
        OnExit(creature);
    }

    /// <summary>
    /// Disables or enables the zone. Disabling takes every creature out; enabling leaves the creatures to the next revalidation, as the reference does.
    /// </summary>
    public void SetEnabled(bool value)
    {
        Enabled = value;
        if (value)
        {
            return;
        }

        foreach (var creature in CharactersInside)
        {
            RemoveCharacter(creature);
        }
    }

    /// <summary>
    /// Whether a creature may be affected by the zone: the zone is enabled, the instance matches, the level and the kind of creature fit. A creature in an
    /// instance is affected only by a zone whose template is that instance's; the port has no templates, so no zone with one applies in an instance.
    /// </summary>
    protected bool IsAffected(Creature creature)
    {
        if (InstanceTemplateId > 0 && creature.InstanceId != WorldRegistry.UniverseInstanceId)
        {
            return false;
        }

        if (!Enabled || creature.Level < MinLevel || creature.Level > MaxLevel)
        {
            return false;
        }

        return Target switch
        {
            ZoneTarget.Creature => true,
            ZoneTarget.Playable => creature is Playable,
            ZoneTarget.Npc => creature is Npc,
            ZoneTarget.Player => creature is Player,
            _ => false,
        };
    }

    /// <summary>The hook for a creature that enters the zone. The creature is already in the set.</summary>
    protected virtual void OnEnter(Creature creature)
    {
    }

    /// <summary>The hook for a creature that leaves the zone. The creature is already out of the set.</summary>
    protected virtual void OnExit(Creature creature)
    {
    }

    /// <summary>
    /// Runs the zone's periodic work at a game tick, for a zone that has one. Returns false when the work has stopped and the zone should leave the task
    /// manager. A zone without periodic work returns false at once.
    /// </summary>
    internal virtual bool RunTimer(int tick) => false;

    public override string ToString() => $"{GetType().Name}[{Id}]";
}
