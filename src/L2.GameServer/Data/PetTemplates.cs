#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/PetDataTable.java (the load of the pet files into a table keyed by the pet's NPC id; the fields the port reads now) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Data;

/// <summary>
/// One pet template of <c>stats/pets</c>: its NPC id, the control item that summons it, and its index. <see cref="Source"/> is the element, which the
/// per-level stat blocks and the feeding of M10b read.
/// </summary>
public sealed record PetTemplate(int Id, int ItemId, int Index, XElement Source);

/// <summary>The pet templates of the datapack, keyed by NPC id.</summary>
public sealed class PetTemplates
{
    private readonly IReadOnlyDictionary<int, PetTemplate> _pets;

    private PetTemplates(IReadOnlyDictionary<int, PetTemplate> pets)
    {
        _pets = pets;
    }

    /// <summary>The number of pet templates.</summary>
    public int Count => _pets.Count;

    /// <summary>The pet template for the NPC id, or null when the datapack has none.</summary>
    public PetTemplate? Find(int npcId) => _pets.GetValueOrDefault(npcId);

    /// <summary>Reads the pet files at the top of <paramref name="petsDirectory"/>.</summary>
    /// <exception cref="InvalidDataException">A file is malformed, or a pet id is defined twice.</exception>
    public static PetTemplates Load(string petsDirectory) =>
        new(DatapackFiles.Overlay(DatapackFiles.Top(petsDirectory), [], ReadFile, "pet template"));

    private static IEnumerable<KeyValuePair<int, PetTemplate>> ReadFile(string file)
    {
        var root = DatapackXml.Load(file).Root ?? throw new InvalidDataException($"{file} has no root element.");
        foreach (var element in root.Elements("pet"))
        {
            var pet = new PetTemplate(element.IntAttribute("id"), element.IntAttribute("itemId"), element.IntAttribute("index"), element);
            yield return new KeyValuePair<int, PetTemplate>(pet.Id, pet);
        }
    }
}
