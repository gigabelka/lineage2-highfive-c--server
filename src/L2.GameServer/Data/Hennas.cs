#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/HennaData.java (the load of hennaList.xml into a table keyed by the henna's dye id; the fields the port reads now) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Data;

/// <summary>
/// One henna (the High Five symbol) of <c>hennaList.xml</c>: its dye id, name, the dye item that draws it, and the level it needs. <see cref="Source"/> is the
/// element, which the henna stat func of M9b reads.
/// </summary>
public sealed record Henna(int DyeId, string DyeName, int DyeItemId, int DyeLevel, XElement Source);

/// <summary>The hennas of the datapack, keyed by dye id.</summary>
public sealed class Hennas
{
    private readonly IReadOnlyDictionary<int, Henna> _hennas;

    private Hennas(IReadOnlyDictionary<int, Henna> hennas)
    {
        _hennas = hennas;
    }

    /// <summary>The number of hennas.</summary>
    public int Count => _hennas.Count;

    /// <summary>The henna with the dye id, or null when the datapack has none.</summary>
    public Henna? Find(int dyeId) => _hennas.GetValueOrDefault(dyeId);

    /// <summary>Reads the henna file.</summary>
    /// <exception cref="InvalidDataException">The file is malformed, or a dye id is defined twice.</exception>
    public static Hennas Load(string file)
    {
        var root = DatapackXml.Load(file).Root ?? throw new InvalidDataException($"{file} has no root element.");
        var hennas = new Dictionary<int, Henna>();
        foreach (var element in root.Elements("henna"))
        {
            var henna = new Henna(
                element.IntAttribute("dyeId"),
                element.StringAttribute("dyeName"),
                element.IntAttribute("dyeItemId"),
                element.IntAttribute("dyeLevel"),
                element);
            if (!hennas.TryAdd(henna.DyeId, henna))
            {
                throw new InvalidDataException($"{file}: henna dye id {henna.DyeId} is defined twice.");
            }
        }

        return new Hennas(hennas);
    }
}
