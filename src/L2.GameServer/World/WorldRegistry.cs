#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/World.java (the object maps, the spawn and the visibility queries) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Collections.Concurrent;
using L2.GameServer.Actors;
using L2.GameServer.AI;
using L2.GameServer.Combat;
using L2.GameServer.Data;
using L2.GameServer.Effects;
using L2.GameServer.Groups;
using L2.GameServer.Instances;
using L2.GameServer.Items;
using L2.GameServer.Movement;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.Time;
using L2.GameServer.Zones;

namespace L2.GameServer.World;

/// <summary>
/// The registry of everything in the world: every object by id, the players, the instances, and the region grid.
/// </summary>
/// <remarks>
/// Visibility is not stored per object. An object sees what stands in the 27 regions around its own, filtered by instance, so
/// a traversal always reflects the current positions. Two instances can therefore hold objects at the same coordinates without
/// seeing each other, because the filter compares instance ids and the regions are shared.
/// </remarks>
public sealed class WorldRegistry
{
    /// <summary>The shared world. Every object starts here.</summary>
    public const int UniverseInstanceId = 0;

    /// <summary>The reserved id that means "any instance". It is never assigned to an object.</summary>
    public const int MultiverseInstanceId = -1;

    private readonly ConcurrentDictionary<int, WorldObject> _objects = new();
    private readonly ConcurrentDictionary<int, Player> _players = new();
    private readonly ConcurrentDictionary<int, InstanceWorld> _instances = new();

    public WorldRegistry(
        WorldRegionGrid grid,
        GameTimeTaskManager clock,
        MovementTaskManager movement,
        CombatTables combat,
        SkillSettings skills,
        PartySettings parties,
        EffectTaskManager effects,
        SkillCastTaskManager casts,
        SkillTable skillTable,
        ZoneManager zones,
        ZoneTaskManager zoneTasks,
        AiSettings aiSettings,
        AttackableTaskManager attackableTasks,
        HitTaskManager hits,
        GroundItemTaskManager groundItems,
        NpcTemplates npcs,
        ObjectIdSource objectIds,
        CategoryData? categories = null,
        ItemTemplates? items = null,
        ItemSettings? itemSettings = null)
    {
        Grid = grid;
        Npcs = npcs;
        ObjectIds = objectIds;
        Categories = categories;
        Items = items;
        ItemSettings = itemSettings ?? L2.GameServer.Items.ItemSettings.Shipped;
        SkillTable = skillTable;
        Clock = clock;
        Movement = movement;
        Combat = combat;
        Skills = skills;
        Parties = parties;
        Effects = effects;
        Casts = casts;
        Zones = zones;
        ZoneTasks = zoneTasks;
        AiSettings = aiSettings;
        AttackableTasks = attackableTasks;
        Hits = hits;
        GroundItems = groundItems;
        _instances[MultiverseInstanceId] = new InstanceWorld(MultiverseInstanceId, pvp: false, exitLocation: null);
        _instances[UniverseInstanceId] = new InstanceWorld(UniverseInstanceId, pvp: false, exitLocation: null);
    }

    public WorldRegionGrid Grid { get; }

    /// <summary>The in-game clock. Movement reads its tick.</summary>
    public GameTimeTaskManager Clock { get; }

    /// <summary>The movement task. Creatures that move register with it.</summary>
    public MovementTaskManager Movement { get; }

    /// <summary>The tables of the combat formulas: the characteristic multipliers, the position bonus, the class multipliers and the settings.</summary>
    public CombatTables Combat { get; }

    /// <summary>The settings of the skills and the effects: the buff limits, the effect tick, and the duration and reuse overrides.</summary>
    public SkillSettings Skills { get; }

    /// <summary>The settings of the parties: the range of a shared kill, the leader rule, the experience cutoff and the party rates.</summary>
    public PartySettings Parties { get; }

    /// <summary>The effect task. A creature's effect list registers with it when it holds a timed buff.</summary>
    public EffectTaskManager Effects { get; }

    /// <summary>The cast task. A creature that starts a cast registers with it, and the task lands the cast when its tick comes.</summary>
    public SkillCastTaskManager Casts { get; }

    /// <summary>The skills the engine names by id and level, such as the skill a trigger casts.</summary>
    public SkillTable SkillTable { get; }

    /// <summary>The zones of the world. A creature is checked against them when it spawns, moves and leaves.</summary>
    public ZoneManager Zones { get; }

    /// <summary>The periodic work of the zones, such as the damage of a zone. A zone asks it to run when a character enters.</summary>
    public ZoneTaskManager ZoneTasks { get; }

    /// <summary>The settings of the monsters: the drift from the spawn, the corpse's time, and the aggro rules of the peace zones.</summary>
    public AiSettings AiSettings { get; }

    /// <summary>The thinking of the monsters and the decay of their corpses. A monster joins it when it spawns.</summary>
    public AttackableTaskManager AttackableTasks { get; }

    /// <summary>The landing of the physical hits. A creature that starts an attack asks the task to land its hit.</summary>
    public HitTaskManager Hits { get; }

    /// <summary>The items on the ground and the sweep that removes them when their time has passed.</summary>
    public GroundItemTaskManager GroundItems { get; }

    /// <summary>The NPC templates of the datapack. A skill that summons a servitor reads its template from here.</summary>
    public NpcTemplates Npcs { get; }

    /// <summary>The source of the object ids of the objects the world makes on its own, such as a summoned servitor.</summary>
    public ObjectIdSource ObjectIds { get; }

    /// <summary>
    /// The categories of <c>CategoryData.xml</c>, which a condition's <c>categoryType</c> check reads. A world built without them, as a unit test's is,
    /// answers every category check with false.
    /// </summary>
    public CategoryData? Categories { get; }

    /// <summary>
    /// The item templates, which the effects and the handlers that grant an item by its id read. A world built without them, as a unit test's is, grants no
    /// item.
    /// </summary>
    public ItemTemplates? Items { get; }

    /// <summary>The item settings of <c>Rates.ini</c>, which a restoration's count is multiplied by.</summary>
    public ItemSettings ItemSettings { get; }

    /// <summary>The notices of every creature: the damage that landed and the deaths. The bridge's event log listens here.</summary>
    public WorldNotices Notices { get; } = new();

    /// <summary>The number of objects in the world, of every kind and every instance. The bridge reports it to show that the world does not grow.</summary>
    public int ObjectCount => _objects.Count;

    /// <summary>
    /// Every object in the world, of every kind and every instance. The enumeration is a snapshot taken when it starts, so an object that leaves while the
    /// caller walks the sequence is still in it; the tasks that walk the whole world tolerate that.
    /// </summary>
    public IEnumerable<WorldObject> Objects => _objects.Values;

    public IEnumerable<Player> Players => _players.Values;

    public IEnumerable<InstanceWorld> Instances => _instances.Values;

    public WorldObject? FindObject(int objectId) => _objects.GetValueOrDefault(objectId);

    public Player? FindPlayer(int objectId) => _players.GetValueOrDefault(objectId);

    /// <summary>The character of a name, ignoring case, or null when no character of that name is in the world. The reference's <c>World.getPlayer</c>.</summary>
    public Player? FindPlayer(string name) =>
        _players.Values.FirstOrDefault(player => string.Equals(player.Name, name, StringComparison.OrdinalIgnoreCase));

    public bool TryGetInstance(int instanceId, out InstanceWorld? instance) => _instances.TryGetValue(instanceId, out instance);

    /// <summary>Every object of type <typeparamref name="T"/> that can be seen from <paramref name="origin"/>: the 27 regions around it, the same instance, and not the origin itself.</summary>
    public static List<T> GetVisibleObjects<T>(WorldObject origin)
        where T : WorldObject
    {
        var result = new List<T>();
        if (origin.Region is null)
        {
            return result;
        }

        foreach (var region in origin.Region.Surrounding)
        {
            foreach (var obj in region.Snapshot())
            {
                if (obj != origin && obj is T match && obj.InstanceId == origin.InstanceId)
                {
                    result.Add(match);
                }
            }
        }

        return result;
    }

    /// <summary>As <see cref="GetVisibleObjects{T}(WorldObject)"/>, limited to objects within <paramref name="range"/> in 3D.</summary>
    public static List<T> GetVisibleObjectsInRange<T>(WorldObject origin, double range)
        where T : WorldObject
    {
        var result = GetVisibleObjects<T>(origin);
        result.RemoveAll(obj => obj.CalculateDistance3D(origin) > range);
        return result;
    }

    /// <summary>Puts an object into the world. The point is clamped into the map first, as the reference does for spawn points.</summary>
    internal void Spawn(WorldObject obj, int x, int y, int z, int instanceId)
    {
        if (obj.IsSpawned)
        {
            throw new InvalidOperationException($"{obj.Name} ({obj.ObjectId}) is already in the world.");
        }

        if (instanceId < 0 || !_instances.TryGetValue(instanceId, out var instance))
        {
            throw new ArgumentOutOfRangeException(nameof(instanceId), instanceId, "The instance does not exist.");
        }

        var clampedX = WorldGeometry.ClampSpawnX(x);
        var clampedY = WorldGeometry.ClampSpawnY(y);
        var region = Grid.Find(clampedX, clampedY, z)
            ?? throw new ArgumentOutOfRangeException(nameof(x), x, "The spawn point is outside the map.");

        // The id is registered first: if it is taken, the object is left exactly as it was.
        AddObject(obj);
        obj.SetPosition(clampedX, clampedY, z);
        obj.SetInstanceIdUnchecked(instanceId);
        obj.IsSpawned = true;
        obj.Region = region;
        Enter(obj, instance);
        region.AddVisibleObject(obj);
        if (obj is Attackable attackable)
        {
            AttackableTasks.Add(attackable);
        }

        if (obj is GroundItem groundItem)
        {
            GroundItems.Add(groundItem);
        }

        if (obj is Creature creature)
        {
            creature.RevalidateZone(force: true);
        }

        WorldVisibility.ShowToNearby(obj);
    }

    /// <summary>Removes an object from the world and from its region. An NPC and a summon also leave their instance; a player keeps its occupancy until it is moved, and its summon leaves with it.</summary>
    internal void Decay(WorldObject obj)
    {
        if (!obj.IsSpawned)
        {
            return;
        }

        // A character takes its summon out of the world with it, as the reference's deleteMe does. The summon keeps its reference to the character.
        if (obj is Player { Summon: { IsSpawned: true } summon })
        {
            Decay(summon);
        }

        WorldVisibility.HideFromNearby(obj);
        obj.IsSpawned = false;
        obj.Region?.RemoveVisibleObject(obj);
        obj.Region = null;
        if (obj is Creature creature)
        {
            creature.LeaveAllZones();
        }

        if (obj is Attackable attackable)
        {
            AttackableTasks.Remove(attackable);
        }

        if (obj is GroundItem groundItem)
        {
            GroundItems.Remove(groundItem);
        }

        RemoveObject(obj);
        if (obj is Npc or Summon && _instances.TryGetValue(obj.InstanceId, out var instance))
        {
            Leave(obj, instance);
        }
    }

    internal void Relocate(WorldObject obj, int x, int y, int z)
    {
        var newRegion = obj.IsSpawned
            ? Grid.Find(x, y, z) ?? throw new ArgumentOutOfRangeException(nameof(x), x, "The position is outside the map.")
            : null;
        if (newRegion is not null && newRegion != obj.Region)
        {
            // What the object sees follows its region, so the characters on both sides of the switch are told, as the reference's region switch does.
            var before = WorldVisibility.VisibleFrom(obj);
            obj.SetPosition(x, y, z);
            obj.Region?.RemoveVisibleObject(obj);
            newRegion.AddVisibleObject(obj);
            obj.Region = newRegion;
            WorldVisibility.ExchangeVisibility(obj, before, WorldVisibility.VisibleFrom(obj));
        }
        else
        {
            obj.SetPosition(x, y, z);
        }

        if (obj.IsSpawned && obj is Creature creature)
        {
            creature.RevalidateZone(force: false);
        }
    }

    /// <summary>
    /// Moves an object into another instance. The instance keeps track of its players and NPCs, so that it can be emptied when it is
    /// destroyed. The shared world (0) keeps no occupancy list, because every object starts there.
    /// </summary>
    internal bool SetInstanceId(WorldObject obj, int instanceId)
    {
        if (instanceId < 0)
        {
            return false;
        }

        var previousId = obj.InstanceId;
        if (previousId == instanceId)
        {
            return true;
        }

        if (!_instances.TryGetValue(instanceId, out var target))
        {
            return false;
        }

        if (_instances.TryGetValue(previousId, out var previous))
        {
            Leave(obj, previous);
        }

        var before = WorldVisibility.VisibleFrom(obj);
        obj.SetInstanceIdUnchecked(instanceId);
        Enter(obj, target);
        WorldVisibility.ExchangeVisibility(obj, before, WorldVisibility.VisibleFrom(obj));
        if (obj is Player { Summon: { IsSpawned: true } summon })
        {
            SetInstanceId(summon, instanceId);
        }

        return true;
    }

    /// <summary>
    /// Moves an object to a point in an instance, in one step: the instance changes, then the position. A point outside the map
    /// is refused before anything changes. Returns false, and changes nothing, when the instance does not exist.
    /// </summary>
    internal bool Teleport(WorldObject obj, int x, int y, int z, int instanceId)
    {
        if (obj.IsSpawned && Grid.Find(x, y, z) is null)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x, "The destination is outside the map.");
        }

        if (!SetInstanceId(obj, instanceId))
        {
            return false;
        }

        Relocate(obj, x, y, z);

        // A summon goes where its owner goes, a little to the side of it, as the reference's teleport of a summon does.
        if (obj is Player { Summon: { IsSpawned: true } summon } owner)
        {
            var (summonX, summonY, summonZ) = Summon.PlaceNear(owner);
            Relocate(summon, summonX, summonY, summonZ);
        }

        return true;
    }

    internal void AddInstance(InstanceWorld instance) => _instances.TryAdd(instance.Id, instance);

    internal bool RemoveInstance(int instanceId) => _instances.TryRemove(instanceId, out _);

    private void AddObject(WorldObject obj)
    {
        if (!_objects.TryAdd(obj.ObjectId, obj))
        {
            throw new InvalidOperationException($"Object id {obj.ObjectId} is already in the world.");
        }

        if (obj is Player player && !_players.TryAdd(player.ObjectId, player))
        {
            _objects.TryRemove(obj.ObjectId, out _);
            throw new InvalidOperationException($"Character {player.Name} is already in the world.");
        }
    }

    private void RemoveObject(WorldObject obj)
    {
        _objects.TryRemove(obj.ObjectId, out _);
        if (obj is Player player)
        {
            _players.TryRemove(player.ObjectId, out _);
        }
    }

    private static void Enter(WorldObject obj, InstanceWorld instance)
    {
        if (instance.Id <= UniverseInstanceId)
        {
            return;
        }

        switch (obj)
        {
            case Player player:
                instance.AddPlayer(player.ObjectId);
                break;
            case Npc npc:
                instance.AddNpc(npc);
                break;
        }
    }

    private static void Leave(WorldObject obj, InstanceWorld instance)
    {
        if (instance.Id <= UniverseInstanceId)
        {
            return;
        }

        switch (obj)
        {
            case Player player:
                instance.RemovePlayer(player.ObjectId);
                break;
            case Npc npc:
                instance.RemoveNpc(npc.ObjectId);
                break;
        }
    }
}
