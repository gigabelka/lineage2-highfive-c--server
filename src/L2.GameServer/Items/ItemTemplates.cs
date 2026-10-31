#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/ItemData.java (the reading of an item element: its id, name, type and bodypart) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml;
using System.Xml.Linq;

namespace L2.GameServer.Items;

/// <summary>
/// The item templates of <c>stats/items/*.xml</c>, read on demand. Each file holds the items of one range of a hundred ids and is named after it
/// (<c>00100-00199.xml</c> holds the ids 100 to 199), so a lookup reads one file, once. This is the minimal loader of M3d, which the item layer
/// needs for the ids in use; the full registry with every stat comes with M4b. An id whose file does not hold it is not in the datapack.
/// </summary>
public sealed class ItemTemplates
{
    private const int IdsPerFile = 100;
    private static readonly IReadOnlyDictionary<int, ItemTemplate> NoItems = new Dictionary<int, ItemTemplate>();

    private readonly string _directory;
    private readonly Dictionary<int, IReadOnlyDictionary<int, ItemTemplate>> _files = [];
    private readonly object _gate = new();

    /// <param name="directory">The directory that holds the item files, <c>data/stats/items</c>.</param>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    public ItemTemplates(string directory)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"The item directory {directory} does not exist.");
        }

        _directory = directory;
    }

    /// <summary>The template of an item, or null when the datapack has none under that id.</summary>
    /// <exception cref="InvalidDataException">The file that holds the id is malformed.</exception>
    public ItemTemplate? Find(int id)
    {
        if (id < 0)
        {
            return null;
        }

        var first = id / IdsPerFile * IdsPerFile;
        lock (_gate)
        {
            if (!_files.TryGetValue(first, out var file))
            {
                file = ReadFile(first);
                _files.Add(first, file);
            }

            return file.GetValueOrDefault(id);
        }
    }

    /// <summary>Reads the file of the range that starts at <paramref name="first"/>. A range with no file holds no items.</summary>
    private IReadOnlyDictionary<int, ItemTemplate> ReadFile(int first)
    {
        var path = Path.Combine(_directory, $"{first:D5}-{first + IdsPerFile - 1:D5}.xml");
        if (!File.Exists(path))
        {
            return NoItems;
        }

        var root = XDocument.Load(path).Root ?? throw new InvalidDataException($"{path} has no root element.");
        var items = new Dictionary<int, ItemTemplate>();
        foreach (var element in root.Elements("item"))
        {
            var item = ReadItem(element, path);
            if (!items.TryAdd(item.Id, item))
            {
                throw new InvalidDataException($"{path}: item {item.Id} is defined twice.");
            }
        }

        return items;
    }

    private static ItemTemplate ReadItem(XElement element, string path)
    {
        var id = XmlConvert.ToInt32(RequiredAttribute(element, "id", path));
        var kind = RequiredAttribute(element, "type", path) switch
        {
            "Weapon" => ItemKind.Weapon,
            "Armor" => ItemKind.Armor,
            "EtcItem" => ItemKind.EtcItem,
            var other => throw new InvalidDataException($"{path}: item {id} has the type '{other}', which is not one the port knows."),
        };

        var bodyPartName = element.Elements("set").FirstOrDefault(set => (string?)set.Attribute("name") == "bodypart")?.Attribute("val")?.Value ?? "none";
        var bodyPart = BodyParts.FromName(bodyPartName)
            ?? throw new InvalidDataException($"{path}: item {id} has the body part '{bodyPartName}', which is not one the port knows.");
        return new ItemTemplate(id, element.Attribute("name")?.Value ?? string.Empty, kind, bodyPart);
    }

    private static string RequiredAttribute(XElement element, string name, string path) =>
        element.Attribute(name)?.Value ?? throw new InvalidDataException($"{path}: an item has no {name} attribute.");
}
