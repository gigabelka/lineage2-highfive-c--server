#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/managers/ZoneManager.java (the load of the zone files, the shapes and the parameters, and the index of the zones by the region they cover) and entity/zone/ZoneRegion.java (the revalidation of the creatures of a region) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Xml.Linq;
using L2.Commons.Xml;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.World;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Zones;

/// <summary>
/// The zones of the world. The zone files are read once, and each zone is indexed by the cells of the plane that its shape covers. A creature is checked
/// against the zones of its own cell and against the zones it is already in, so a move costs a lookup and not a scan of every zone.
/// </summary>
/// <remarks>
/// The reference's index is a grid of 32768 units, and it is built for the whole map. The port's cells are 2048 units, the size of a region of the world grid,
/// which keeps each cell's list short for the 1,727 zones of the datapack. A zone that the data gives to a castle keeps its castle id, and its castle part
/// is not ported (see <see cref="DamageZone"/>).
/// </remarks>
public sealed class ZoneManager
{
    /// <summary>The side of a cell of the index, in units. It is a power of two, so the cell of a coordinate is its shift.</summary>
    private const int CellShift = 11;

    /// <summary>The first id given to a zone the data does not give one, as the reference counts up from 300000.</summary>
    private const int FirstDynamicId = 300000;

    private readonly Dictionary<int, ZoneType> _zones;
    private readonly Dictionary<long, List<ZoneType>> _cells = [];

    /// <summary>A manager that holds no zone, for a world that has none.</summary>
    public static ZoneManager Empty { get; } = new([]);

    /// <param name="zones">The zones. A zone with the same id as an earlier one replaces it.</param>
    public ZoneManager(IEnumerable<ZoneType> zones)
    {
        _zones = zones.ToDictionary(zone => zone.Id);
        foreach (var zone in _zones.Values)
        {
            IndexZone(zone);
        }
    }

    /// <summary>The number of zones.</summary>
    public int Count => _zones.Count;

    /// <summary>Every zone, in no particular order.</summary>
    public IEnumerable<ZoneType> All => _zones.Values;

    /// <summary>The zone with the id, or null.</summary>
    public ZoneType? Find(int id) => _zones.GetValueOrDefault(id);

    /// <summary>The zones of one type, such as the peace zones.</summary>
    public IEnumerable<T> OfType<T>()
        where T : ZoneType => _zones.Values.OfType<T>();

    /// <summary>
    /// Checks a creature against the zones: the zones of its cell, which may hold it now, and the zones it is in, which may have to let it go. A creature in a
    /// zone's shape enters it, and one outside leaves it.
    /// </summary>
    internal void Revalidate(Creature creature)
    {
        var candidates = new HashSet<ZoneType>(creature.ZonesIn);
        if (_cells.TryGetValue(CellKey(creature.X >> CellShift, creature.Y >> CellShift), out var cell))
        {
            candidates.UnionWith(cell);
        }

        foreach (var zone in candidates)
        {
            zone.RevalidateInZone(creature);
        }
    }

    /// <summary>
    /// Reads the zone files of the directory, with the zones that the datapack's zone types name. A zone whose type, shape or parameter is unknown is logged
    /// and left out, and the others are loaded.
    /// </summary>
    /// <param name="zonesDirectory"><c>data/zones</c>.</param>
    /// <param name="settings">The peace mode.</param>
    /// <param name="townPoint">The point a character is sent to when a boss's lair refuses it, when the zone names no point of its own.</param>
    /// <param name="logger">Where the problems in the files are reported.</param>
    public static ZoneManager Load(string zonesDirectory, ZoneSettings settings, Location townPoint, ILogger logger)
    {
        var zones = new Dictionary<int, ZoneType>();
        var nextDynamicId = FirstDynamicId;
        foreach (var file in DatapackFiles.Top(zonesDirectory))
        {
            var root = DatapackXml.Load(file).Root ?? throw new InvalidDataException($"{file} has no root element.");
            if (!root.BoolAttribute("enabled", defaultValue: true))
            {
                continue;
            }

            foreach (var element in root.Elements("zone"))
            {
                var zone = ReadZone(element, Path.GetFileName(file), settings, townPoint, ref nextDynamicId, logger);
                if (zone is null)
                {
                    continue;
                }

                if (zones.ContainsKey(zone.Id))
                {
                    logger.LogInformation("Zone {ZoneId} in {File} replaces an earlier definition.", zone.Id, Path.GetFileName(file));
                }

                zones[zone.Id] = zone;
            }
        }

        return new ZoneManager(zones.Values);
    }

    private static ZoneType? ReadZone(
        XElement element,
        string file,
        ZoneSettings settings,
        Location townPoint,
        ref int nextDynamicId,
        ILogger logger)
    {
        var type = element.Attribute("type")?.Value;
        if (type is null)
        {
            logger.LogWarning("A zone in {File} has no type; it is skipped.", file);
            return null;
        }

        try
        {
            var id = element.Attribute("id") is { } idAttribute ? int.Parse(idAttribute.Value, CultureInfo.InvariantCulture) : nextDynamicId++;
            var form = ReadForm(element, type, id, file, logger);
            if (form is null)
            {
                return null;
            }

            var zone = CreateType(type, id, form, settings, townPoint);
            if (zone is null)
            {
                logger.LogWarning("Zone {ZoneId} in {File} has the type {Type}, which the port does not implement; it is skipped.", id, file, type);
                return null;
            }

            zone.Name = element.Attribute("name")?.Value;
            foreach (var stat in element.Elements("stat"))
            {
                var name = stat.StringAttribute("name");
                if (!zone.SetParameter(name, stat.StringAttribute("val")))
                {
                    logger.LogWarning("Zone {ZoneId} in {File} has the parameter {Parameter}, which the port does not read; it is ignored.", id, file, name);
                }
            }

            if (zone is RespawnZone respawn)
            {
                foreach (var race in element.Elements("race"))
                {
                    respawn.AddRacePoint(race.StringAttribute("name"), race.StringAttribute("point"));
                }
            }

            if (element.Elements("spawn").Any())
            {
                logger.LogWarning("Zone {ZoneId} in {File} has spawn points, which the port does not read; they are ignored.", id, file);
            }

            return zone;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Zone in {File} could not be read; it is skipped.", file);
            return null;
        }
    }

    /// <summary>
    /// The shape of a zone from its <c>shape</c> and its nodes, as the reference reads them: a cuboid has two nodes, a polygon at least three, and a cylinder
    /// one node and a radius.
    /// </summary>
    private static ZoneForm? ReadForm(XElement element, string type, int id, string file, ILogger logger)
    {
        var minZ = element.IntAttribute("minZ");
        var maxZ = element.IntAttribute("maxZ");
        var nodes = element.Elements("node").Select(node => (X: node.IntAttribute("X"), Y: node.IntAttribute("Y"))).ToArray();
        var shape = element.StringAttribute("shape", string.Empty);
        switch (shape)
        {
            case "Cuboid" when nodes.Length == 2:
                return new ZoneCuboid(nodes[0].X, nodes[1].X, nodes[0].Y, nodes[1].Y, minZ, maxZ);
            case "NPoly" when nodes.Length > 2:
                return new ZoneNPolygon(nodes.Select(node => node.X).ToArray(), nodes.Select(node => node.Y).ToArray(), minZ, maxZ);
            case "Cylinder" when nodes.Length == 1 && element.IntAttribute("rad") > 0:
                return new ZoneCylinder(nodes[0].X, nodes[0].Y, minZ, maxZ, element.IntAttribute("rad"));
            default:
                logger.LogWarning("Zone {ZoneId} ({Type}) in {File} has the shape {Shape} with {Count} nodes, which is not valid; it is skipped.", id, type, file, shape, nodes.Length);
                return null;
        }
    }

    /// <summary>The zone of a type name. A name the port does not implement gives null, and the zone is left out.</summary>
    private static ZoneType? CreateType(string type, int id, ZoneForm form, ZoneSettings settings, Location townPoint) => type switch
    {
        "PeaceZone" => new PeaceZone(id, form, settings),
        "ArenaZone" => new ArenaZone(id, form),
        "NoPvPZone" => new NoPvPZone(id, form, settings),
        "TownZone" => new TownZone(id, form),
        "NoRestartZone" => new NoRestartZone(id, form),
        "ConditionZone" => new ConditionZone(id, form),
        "RespawnZone" => new RespawnZone(id, form),
        "DamageZone" => new DamageZone(id, form),
        "EffectZone" => new EffectZone(id, form),
        "BossZone" => new BossZone(id, form, townPoint),
        _ => null,
    };

    /// <summary>Lists the zone in every cell its shape's box covers.</summary>
    private void IndexZone(ZoneType zone)
    {
        var box = zone.Form.Box;
        for (var x = box.MinX >> CellShift; x <= box.MaxX >> CellShift; x++)
        {
            for (var y = box.MinY >> CellShift; y <= box.MaxY >> CellShift; y++)
            {
                var key = CellKey(x, y);
                if (!_cells.TryGetValue(key, out var cell))
                {
                    cell = [];
                    _cells[key] = cell;
                }

                cell.Add(zone);
            }
        }
    }

    private static long CellKey(int cellX, int cellY) => ((long)cellX << 32) | (uint)cellY;
}
