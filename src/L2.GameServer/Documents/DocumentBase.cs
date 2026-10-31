#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/DocumentBase.java (the element readers that the skill and item documents share: tables, values, bean sets, level tables, parameters, funcs and effects) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Documents;

/// <summary>
/// The reader that the skill and item documents share. In the datapack's dialect a table (<c>&lt;table name="#power"&gt;</c>) can stand in for any
/// value, and a func, an effect or a condition is written the same way wherever it appears. Each method reads one of those forms.
/// </summary>
/// <remarks>
/// The reference logs a broken element and goes on with the rest of the file. The port stops with an <see cref="InvalidDataException"/> that names the
/// file, the line and the element, because a value the reader cannot place would otherwise reach a stat or a skill unnoticed.
/// </remarks>
public abstract partial class DocumentBase
{
    private static readonly HashSet<string> IgnoredParameterElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "param", "conditions", "effect", "add", "sub", "mul", "div", "set", "share", "enchant", "enchanthp",
    };

    private static readonly HashSet<string> FuncElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "add", "sub", "mul", "div", "set", "share", "enchant", "enchanthp",
    };

    private static readonly Regex TableItem = new("[^,;]+", RegexOptions.CultureInvariant);

    private readonly Dictionary<string, string[]> _tables = new(StringComparer.Ordinal);

    /// <param name="filePath">The file the document is read from. Every error names it.</param>
    protected DocumentBase(string filePath)
    {
        FilePath = filePath;
    }

    /// <summary>The file the document is read from.</summary>
    public string FilePath { get; }

    /// <summary>
    /// The level that a value is read at. <see cref="SkillLevel"/> is the number the skill carries for that level (101 for the first level of enchant
    /// route 1), and <see cref="TableIndex"/> is the position in a table that the level reads, counted from zero. A null index means that no level
    /// applies, so a table reference cannot be resolved.
    /// </summary>
    protected readonly record struct ParseContext(int SkillLevel, int? TableIndex);

    /// <summary>What a template element holds: its <c>conditions</c> block, and the funcs and effects it attaches.</summary>
    protected sealed record TemplateBody(ConditionBlock? Block, IReadOnlyList<FuncTemplate> Funcs, IReadOnlyList<EffectTemplate> Effects);

    /// <summary>Forgets the tables. A table belongs to the item or skill that defines it.</summary>
    protected void ClearTables() => _tables.Clear();

    /// <summary>Whether the element has the name, ignoring case, as the reference's name checks do.</summary>
    protected static bool IsElement(XElement element, string name) => string.Equals(element.Name.LocalName, name, StringComparison.OrdinalIgnoreCase);

    /// <summary>Reads a <c>table</c> element: its name starts with '#', and its values follow, separated by white space.</summary>
    protected void ParseTable(XElement element)
    {
        var name = element.StringAttribute("name");
        if (!name.StartsWith('#'))
        {
            throw new InvalidDataException($"{XmlElementExtensions.Location(element)}: the table name {name} does not start with #.");
        }

        _tables[name] = element.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }

    /// <summary>
    /// The text a value stands for. Each item of the value, where items are separated by a comma or a semicolon, that starts with '#' names a table and
    /// is replaced by the entry for <paramref name="index"/>, counted from zero. Any other item is kept. So <c>#npcId,150,false</c> reads its first item
    /// from the table, as the reference's condition readers do for their lists.
    /// </summary>
    /// <exception cref="InvalidDataException">A table is not defined, a value is read with no level, or a table is too short for the level.</exception>
    protected string ResolveValue(string value, int? index, XElement element)
    {
        if (!value.Contains('#', StringComparison.Ordinal))
        {
            return value;
        }

        return TableItem.Replace(value, match => match.Value.Trim().StartsWith('#')
            ? LookUpTable(match.Value.Trim(), index, element)
            : match.Value);
    }

    /// <summary>The entry of a table for a level.</summary>
    private string LookUpTable(string name, int? index, XElement element)
    {
        if (!_tables.TryGetValue(name, out var table))
        {
            throw new InvalidDataException($"{XmlElementExtensions.Location(element)}: the table {name} is not defined.");
        }

        if (index is not { } entry)
        {
            throw new InvalidDataException($"{XmlElementExtensions.Location(element)}: the table {name} is read where no level applies.");
        }

        if (entry < 0 || entry >= table.Length)
        {
            throw new InvalidDataException($"{XmlElementExtensions.Location(element)}: the table {name} has {table.Length} values, and level {entry + 1} has none.");
        }

        return table[entry];
    }

    /// <summary>
    /// Reads an element whose text is its value, as <c>&lt;reuseDelay&gt;3000&lt;/reuseDelay&gt;</c> does. The key is the element's name, or its
    /// <c>name</c> attribute when it has one. An empty element sets nothing.
    /// </summary>
    protected void ParseElementValue(XElement element, StatSet set, int level)
    {
        var value = element.Value.Trim();
        if (value.Length == 0)
        {
            return;
        }

        var name = element.Attribute("name")?.Value.Trim() ?? element.Name.LocalName.Trim();
        set.Set(name, ResolveValue(value, level - 1, element));
    }

    /// <summary>Reads a <c>set</c> element: its <c>name</c> is the key, and its <c>val</c> attribute, or else its text, is the value.</summary>
    protected void ParseBeanSet(XElement element, StatSet set, int level)
    {
        if (element.Attribute("name") is not { } nameAttribute)
        {
            return;
        }

        var value = (element.Attribute("val")?.Value ?? element.Value).Trim();
        if (value.Length == 0)
        {
            return;
        }

        set.Set(nameAttribute.Value.Trim(), ResolveValue(value, level - 1, element));
    }

    /// <summary>
    /// Reads an element that takes its value from a level table in an attribute: <c>levelValues="40 45 50"</c> for the base levels, and
    /// <c>subLevel2Values="..."</c> for enchant route 2. The value is the entry for the level. A level with no entry sets nothing.
    /// </summary>
    protected static void ParseInlineLevelTable(XElement element, StatSet set, int level, int route)
    {
        var attributeName = route == 0 ? "levelValues" : $"subLevel{route}Values";
        if (element.Attribute(attributeName) is not { } attribute)
        {
            return;
        }

        var values = attribute.Value.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (level > 0 && level <= values.Length)
        {
            set.Set(element.Name.LocalName.Trim(), values[level - 1]);
        }
    }

    /// <summary>
    /// Reads what a template element holds, as the reference's parseTemplate does: its <c>conditions</c> block, which applies to the funcs and effects
    /// inside it, then those funcs and effects. A func can sit only in an effect, and an effect cannot sit in an effect.
    /// </summary>
    protected TemplateBody ParseBody(XElement element, ParseContext context, bool inEffect)
    {
        var block = element.Elements().FirstOrDefault(child => IsElement(child, "conditions")) is { } conditions
            ? ParseConditionBlock(conditions, context)
            : null;
        var attachCondition = block?.Condition;
        var funcs = new List<FuncTemplate>();
        var effects = new List<EffectTemplate>();
        foreach (var child in element.Elements())
        {
            if (IsElement(child, "effect"))
            {
                if (inEffect)
                {
                    throw new InvalidDataException($"{XmlElementExtensions.Location(child)}: an effect cannot sit inside another effect.");
                }

                effects.Add(ParseEffect(child, context, attachCondition));
            }
            else if (FuncElements.Contains(child.Name.LocalName))
            {
                ParseFuncElement(child, child.Name.LocalName.ToLowerInvariant(), attachCondition, context, inEffect, funcs);
            }
        }

        return new TemplateBody(block, funcs, effects);
    }

    /// <summary>
    /// Reads a func element. One written with a <c>stat</c> or a <c>val</c> attribute is a func for that stat. One written with none takes each of its
    /// child elements as a stat, with its text as the value.
    /// </summary>
    private void ParseFuncElement(XElement element, string name, ConditionNode? attachCondition, ParseContext context, bool inEffect, List<FuncTemplate> funcs)
    {
        if (!inEffect)
        {
            throw new InvalidDataException($"{XmlElementExtensions.Location(element)}: the func <{element.Name.LocalName}> sits outside an effect, and only an effect takes funcs.");
        }

        if (element.Attribute("stat") is not null || element.Attribute("val") is not null)
        {
            if (element.Attribute("stat") is not null)
            {
                funcs.Add(ParseFunc(element, name, attachCondition, context));
            }

            return;
        }

        foreach (var stat in element.Elements())
        {
            var value = ParseNumber(ResolveValue(stat.Value.Trim(), context.TableIndex, stat), stat);
            funcs.Add(new FuncTemplate(name, stat.Name.LocalName, -1, value, attachCondition, ParseFirstCondition(stat, context)));
        }
    }

    /// <summary>The func that a <c>stat</c> element names. Its order is -1 unless it has an <c>order</c> attribute.</summary>
    private FuncTemplate ParseFunc(XElement element, string name, ConditionNode? attachCondition, ParseContext context) =>
        new(
            name,
            element.StringAttribute("stat"),
            element.IntAttribute("order", -1),
            ParseFuncValue(element, context.TableIndex),
            attachCondition,
            ParseFirstCondition(element, context));

    /// <summary>The value of a func: its <c>val</c> attribute, else the text of its <c>value</c> child, else its own text. Empty means zero.</summary>
    private double ParseFuncValue(XElement element, int? tableIndex)
    {
        var text = element.Attribute("val")?.Value;
        if (text is null)
        {
            text = element.Elements().FirstOrDefault(child => IsElement(child, "value"))?.Value.Trim();
            if (string.IsNullOrEmpty(text))
            {
                text = element.Value.Trim();
            }
        }

        return string.IsNullOrEmpty(text) ? 0 : ParseNumber(ResolveValue(text, tableIndex, element), element);
    }

    /// <summary>
    /// Reads an effect: its attributes with their table references resolved, its parameters, its apply condition, its funcs and, for a
    /// <c>RestorationRandom</c>, its items.
    /// </summary>
    protected EffectTemplate ParseEffect(XElement element, ParseContext context, ConditionNode? attachCondition)
    {
        var attributes = new StatSet();
        foreach (var attribute in element.Attributes())
        {
            attributes.Set(attribute.Name.LocalName, ResolveValue(attribute.Value, context.TableIndex, element));
        }

        var name = ResolveValue(element.StringAttribute("name"), context.TableIndex, element);
        var parameters = ParseParameters(element, context);
        var applyCondition = ParseFirstCondition(element, context);
        var restorationItems = name == "RestorationRandom" ? ParseRestorationItems(element, context) : null;
        var body = ParseBody(element, context, inEffect: true);
        return new EffectTemplate(name, attributes, parameters, body.Funcs, attachCondition, applyCondition, restorationItems);
    }

    /// <summary>
    /// The parameters of an effect: the attributes of its <c>param</c> elements, then its own child elements. A child with <c>value</c> children is a
    /// level table, and the skill's level picks its value. A child with only text is a value for every level.
    /// </summary>
    private StatSet ParseParameters(XElement effect, ParseContext context)
    {
        var parameters = new StatSet();
        foreach (var param in effect.Elements("param"))
        {
            foreach (var attribute in param.Attributes())
            {
                parameters.Set(attribute.Name.LocalName, ResolveValue(attribute.Value, context.TableIndex, param));
            }
        }

        foreach (var child in effect.Elements())
        {
            var name = child.Name.LocalName;
            if (IgnoredParameterElements.Contains(name))
            {
                continue;
            }

            if (child.Elements("value").Any(value => value.Attribute("level") is not null))
            {
                if (ParseLevelValues(child, context).TryGetValue(context.SkillLevel, out var levelValue))
                {
                    parameters.Set(name, levelValue);
                }
            }
            else if (!child.HasElements)
            {
                parameters.Set(name, ResolveValue(child.Value.Trim(), context.TableIndex, child));
            }
        }

        return parameters;
    }

    /// <summary>The <c>value</c> children of a level table, keyed by the level each one names.</summary>
    private Dictionary<int, string> ParseLevelValues(XElement element, ParseContext context)
    {
        var values = new Dictionary<int, string>();
        foreach (var value in element.Elements("value"))
        {
            if (value.Attribute("level") is { } level)
            {
                values[ParseInteger(level.Value, value)] = ResolveValue(value.Value.Trim(), context.TableIndex, value);
            }
        }

        return values;
    }

    /// <summary>
    /// The items of a <c>RestorationRandom</c>. Its <c>items</c> element is either one list of <c>item</c> elements, or a set of <c>value</c> elements
    /// that each give the list for one skill level. The list for the skill's own level is the one kept.
    /// </summary>
    private IReadOnlyList<RestorationGroup>? ParseRestorationItems(XElement effect, ParseContext context)
    {
        if (effect.Elements().FirstOrDefault(child => child.Name.LocalName == "items") is not { } itemsElement)
        {
            return null;
        }

        if (itemsElement.Elements().FirstOrDefault() is { } first && first.Name.LocalName == "value")
        {
            IReadOnlyList<RestorationGroup>? kept = null;
            foreach (var value in itemsElement.Elements("value"))
            {
                var level = value.Attribute("level") is { } levelAttribute ? ParseInteger(levelAttribute.Value, value) : 1;
                if (level == context.SkillLevel)
                {
                    kept = value.Elements("item").Select(ParseRestorationGroup).ToList();
                }
            }

            return kept;
        }

        return itemsElement.Elements("item").Select(ParseRestorationGroup).ToList();
    }

    /// <summary>One <c>item</c> of a restoration: the chance it is rolled at (100 when none is given), and the items it gives.</summary>
    private RestorationGroup ParseRestorationGroup(XElement element)
    {
        var chance = element.Attribute("chance") is { } chanceAttribute
            ? float.Parse(chanceAttribute.Value, NumberStyles.Float, CultureInfo.InvariantCulture)
            : 100f;
        var items = element.Elements("item").Select(item =>
        {
            var id = ParseInteger(item.StringAttribute("id"), item);
            if (id <= 0)
            {
                throw new InvalidDataException($"{XmlElementExtensions.Location(item)}: the restoration item has the id {id}, which is not above zero.");
            }

            return new RestorationItem(
                id,
                item.Attribute("count") is { } count ? long.Parse(count.Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture) : 1L,
                item.IntAttribute("minEnchant", 0),
                item.IntAttribute("maxEnchant", 0));
        }).ToList();
        return new RestorationGroup(chance, items);
    }

    /// <summary>A number as the datapack writes it, read with the invariant culture.</summary>
    /// <exception cref="InvalidDataException">The text is not a number.</exception>
    protected static double ParseNumber(string text, XElement element) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new InvalidDataException($"{XmlElementExtensions.Location(element)}: '{text}' is not a number.");

    /// <summary>An integer as the datapack writes it: decimal, with an optional sign.</summary>
    /// <exception cref="InvalidDataException">The text is not an integer.</exception>
    protected static int ParseInteger(string text, XElement element) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw new InvalidDataException($"{XmlElementExtensions.Location(element)}: '{text}' is not an integer.");
}
