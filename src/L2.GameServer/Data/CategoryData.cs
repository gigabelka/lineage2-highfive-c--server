#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/CategoryData.java (the load of CategoryData.xml: each category name with the class ids it holds) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Xml;

namespace L2.GameServer.Data;

/// <summary>A category of <c>CategoryData.xml</c>: its name, and the class ids that belong to it.</summary>
public sealed record Category(string Name, IReadOnlyList<int> ClassIds);

/// <summary>The categories of the datapack, keyed by name.</summary>
public sealed class CategoryData
{
    private readonly IReadOnlyDictionary<string, Category> _categories;

    private CategoryData(IReadOnlyDictionary<string, Category> categories)
    {
        _categories = categories;
    }

    /// <summary>The number of categories.</summary>
    public int Count => _categories.Count;

    /// <summary>The category with the name, or null when the datapack has none.</summary>
    public Category? Find(string name) => _categories.GetValueOrDefault(name);

    /// <summary>Reads the category file.</summary>
    /// <exception cref="InvalidDataException">The file is malformed, or a category name is defined twice.</exception>
    public static CategoryData Load(string file)
    {
        var root = DatapackXml.Load(file).Root ?? throw new InvalidDataException($"{file} has no root element.");
        var categories = new Dictionary<string, Category>(StringComparer.Ordinal);
        foreach (var element in root.Elements("category"))
        {
            var name = element.StringAttribute("name");
            var classIds = element.Elements("id").Select(id => int.Parse(id.Value.Trim(), System.Globalization.CultureInfo.InvariantCulture)).ToList();
            if (!categories.TryAdd(name, new Category(name, classIds)))
            {
                throw new InvalidDataException($"{file}: category {name} is defined twice.");
            }
        }

        return new CategoryData(categories);
    }
}
