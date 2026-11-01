#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/ArmorSetData.java (the load of the armour set files into a table keyed by set id; the fields the port reads now) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Data;

/// <summary>
/// One armour set of <c>stats/armorsets</c>: its id, and the pieces it is made of, each a body part with an item id. <see cref="Source"/> is the element,
/// which the set bonuses of M9a read.
/// </summary>
public sealed record ArmorSet(int Id, XElement Source);

/// <summary>The armour sets of the datapack, keyed by set id.</summary>
public sealed class ArmorSets
{
    private readonly IReadOnlyDictionary<int, ArmorSet> _sets;

    private ArmorSets(IReadOnlyDictionary<int, ArmorSet> sets)
    {
        _sets = sets;
    }

    /// <summary>The number of armour sets.</summary>
    public int Count => _sets.Count;

    /// <summary>The armour set with the id, or null when the datapack has none.</summary>
    public ArmorSet? Find(int id) => _sets.GetValueOrDefault(id);

    /// <summary>Every armour set of the datapack, in no particular order.</summary>
    public IEnumerable<ArmorSet> All => _sets.Values;

    /// <summary>Reads the armour set files at the top of <paramref name="armorSetsDirectory"/>.</summary>
    /// <exception cref="InvalidDataException">A file is malformed, or a set id is defined twice.</exception>
    public static ArmorSets Load(string armorSetsDirectory) =>
        new(DatapackFiles.Overlay(DatapackFiles.Top(armorSetsDirectory), [], ReadFile, "armour set"));

    private static IEnumerable<KeyValuePair<int, ArmorSet>> ReadFile(string file)
    {
        var root = DatapackXml.Load(file).Root ?? throw new InvalidDataException($"{file} has no root element.");
        foreach (var element in root.Elements("set"))
        {
            var set = new ArmorSet(element.IntAttribute("id"), element);
            yield return new KeyValuePair<int, ArmorSet>(set.Id, set);
        }
    }
}
