#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/DocumentItem.java (the reading of an item element: its set, its stat funcs, its item skills, its capsuled items and its conditions, and the enchant funcs that a weapon and an armour get) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Xml.Linq;
using L2.Commons.Xml;
using L2.GameServer.Items;

namespace L2.GameServer.Documents;

/// <summary>
/// Reads one file of <c>data/stats/items</c>. Each <c>item</c> element becomes an <see cref="ItemDefinition"/>, in the order the file gives them.
/// </summary>
/// <remarks>
/// The reference builds a Java object for each item, and its class decides the item's type. The port keeps the class as <see cref="ItemKind"/> and
/// decides the enchant funcs from the set the item has at that point, which is what the reference's constructors read. The reference catches an item
/// that fails and goes on; the port stops with an <see cref="InvalidDataException"/> that names the file and the line.
/// </remarks>
public sealed class ItemDocument : DocumentBase
{
    /// <summary>
    /// The operation that each XML stat name of a <c>stats</c> block takes: <c>set</c> for the stats the reference sets, <c>add</c> for those it adds to,
    /// and <c>mul</c> for magic success resistance. The names are the Stat enum's, and a name outside this table gives no func.
    /// </summary>
    private static readonly Dictionary<string, string> StatOperations = new(StringComparer.Ordinal)
    {
        ["pAtk"] = "set",
        ["pAtkSpd"] = "set",
        ["pAtkRange"] = "set",
        ["critRate"] = "set",
        ["mAtk"] = "set",
        ["sDef"] = "set",
        ["rShld"] = "set",
        ["accCombat"] = "add",
        ["rEvas"] = "add",
        ["randomDamage"] = "add",
        ["pDef"] = "add",
        ["mDef"] = "add",
        ["maxMp"] = "add",
        ["firePower"] = "add",
        ["waterPower"] = "add",
        ["windPower"] = "add",
        ["earthPower"] = "add",
        ["holyPower"] = "add",
        ["darkPower"] = "add",
        ["fireRes"] = "add",
        ["waterRes"] = "add",
        ["windRes"] = "add",
        ["earthRes"] = "add",
        ["holyRes"] = "add",
        ["darkRes"] = "add",
        ["magicSuccRes"] = "mul",
    };

    /// <summary>An item reads its tables and values at its own level, which is the first.</summary>
    private static readonly ParseContext ItemContext = new(SkillLevel: 0, TableIndex: null);

    /// <param name="filePath">The item file to read.</param>
    public ItemDocument(string filePath)
        : base(filePath)
    {
    }

    /// <summary>Reads the items of the file. The root is a <c>list</c> whose <c>item</c> children are the items.</summary>
    /// <exception cref="InvalidDataException">An item does not match the dialect.</exception>
    public IReadOnlyList<ItemDefinition> Read()
    {
        var root = DatapackXml.Load(FilePath).Root ?? throw new InvalidDataException($"{FilePath} has no root element.");
        if (!IsElement(root, "list"))
        {
            return [];
        }

        return root.Elements().Where(child => IsElement(child, "item")).Select(ReadItem).ToList();
    }

    private ItemDefinition ReadItem(XElement element)
    {
        ClearTables();
        var id = element.IntAttribute("id");
        var kind = ParseKind(element.StringAttribute("type"), element);
        var name = element.StringAttribute("name");
        var set = new StatSet();
        set.Set("item_id", id.ToString(CultureInfo.InvariantCulture));
        set.Set("name", name);

        var funcs = new List<FuncTemplate>();
        var conditions = new List<ConditionBlock>();
        var capsuledItems = new List<ExtractableProduct>();
        var created = false;
        foreach (var child in element.Elements())
        {
            if (IsElementValue(child))
            {
                ParseElementValue(child, set, 1);
            }
            else if (IsElement(child, "table"))
            {
                RefuseAfterCreation(created, "table", element);
                ParseTable(child);
            }
            else if (IsElement(child, "set"))
            {
                RefuseAfterCreation(created, "set", element);
                ParseBeanSet(child, set, 1);
            }
            else if (IsElement(child, "stats"))
            {
                created = true;
                ReadStats(child, id, kind, name, set, funcs);
            }
            else if (IsElement(child, "skills"))
            {
                ReadSkills(child, set);
            }
            else if (IsElement(child, "capsuled_items"))
            {
                created = true;
                capsuledItems.AddRange(ReadCapsuledItems(child));
            }
            else if (IsElement(child, "conditions"))
            {
                created = true;
                if (ParseConditionBlock(child, ItemContext) is { } block)
                {
                    conditions.Add(block);
                }
            }
        }

        return new ItemDefinition(id, name, kind, set, funcs, conditions, capsuledItems);
    }

    /// <summary>
    /// The funcs of a <c>stats</c> block, then the enchant funcs. A weapon gets an enchant func on its attack and magic attack. An armour gets one on its
    /// shield defence when it is a shield, on its magic defence when it is an accessory, and on its power defence otherwise. An item that already has
    /// an enchant func gets none.
    /// </summary>
    private static void ReadStats(XElement element, int id, ItemKind kind, string name, StatSet set, List<FuncTemplate> funcs)
    {
        foreach (var stat in element.Elements("stat"))
        {
            var statName = stat.StringAttribute("type");
            var value = ParseNumber(stat.Value.Trim(), stat);
            if (StatOperations.TryGetValue(statName, out var operation))
            {
                funcs.Add(new FuncTemplate(operation, statName, 0, value, null, null));
            }
        }

        if (funcs.Any(func => func.Name == "enchant"))
        {
            return;
        }

        if (kind == ItemKind.Armor)
        {
            var stat = IsShield(set) ? "sDef" : IsAccessory(id, kind, name, set) ? "mDef" : "pDef";
            funcs.Add(EnchantFunc(stat));
        }
        else if (kind == ItemKind.Weapon)
        {
            funcs.Add(EnchantFunc("pAtk"));
            funcs.Add(EnchantFunc("mAtk"));
        }
    }

    /// <summary>
    /// A shield is an armour whose <c>armor_type</c> is <c>SHIELD</c>, or one with no armour type that is worn on the left hand. The reference
    /// assigns the type that way.
    /// </summary>
    private static bool IsShield(StatSet set)
    {
        var armorType = set.Get("armor_type") ?? "NONE";
        return armorType == "SHIELD" || (armorType == "NONE" && set.Get("bodypart") == "lhand");
    }

    /// <summary>An accessory is an armour worn on a ring, an earring, a necklace or a bracelet. The reference classes it so from its body part.</summary>
    private static bool IsAccessory(int id, ItemKind kind, string name, StatSet set)
    {
        var bodyPart = BodyParts.FromName(set.Get("bodypart") ?? "none") ?? BodyPart.None;
        return new ItemTemplate(id, name, kind, bodyPart).IsAccessory;
    }

    private static FuncTemplate EnchantFunc(string stat) => new("enchant", stat, 0, 0, null, null);

    /// <summary>The skills of a <c>skills</c> block. Each one is written into the set under the key of its <see cref="ItemSkillType"/>.</summary>
    private static void ReadSkills(XElement element, StatSet set)
    {
        foreach (var skill in element.Elements().Where(child => IsElement(child, "skill")))
        {
            var reference = $"{skill.IntAttribute("id")}-{skill.IntAttribute("level")}";
            var chance = skill.IntAttribute("type_chance", 100).ToString(CultureInfo.InvariantCulture);
            switch (ParseSkillType(skill))
            {
                case ItemSkillType.Normal:
                    set.Set("item_skill", set.Get("item_skill") is { } previous ? previous + ";" + reference : reference);
                    break;
                case ItemSkillType.OnEnchant4:
                    set.Set("enchant4_skill", reference);
                    break;
                case ItemSkillType.OnUnequip:
                    set.Set("unequip_skill", reference);
                    break;
                case ItemSkillType.OnCriticalSkill:
                    set.Set("oncrit_skill", reference);
                    set.Set("oncrit_chance", chance);
                    break;
                case ItemSkillType.OnMagicSkill:
                    set.Set("onmagic_skill", reference);
                    set.Set("onmagic_chance", chance);
                    break;
            }
        }
    }

    /// <summary>The items a capsule gives. Each one's count range is read as a long, and its chance as a number of percent.</summary>
    private static List<ExtractableProduct> ReadCapsuledItems(XElement element) =>
        element.Elements("item")
            .Select(item => new ExtractableProduct(
                item.IntAttribute("id"),
                item.LongAttribute("min"),
                item.LongAttribute("max"),
                item.DoubleAttribute("chance"),
                item.IntAttribute("minEnchant", 0),
                item.IntAttribute("maxEnchant", 0)))
            .ToList();

    /// <summary>An element with no attributes whose content is text, as <c>&lt;weight&gt;1200&lt;/weight&gt;</c> is.</summary>
    private static bool IsElementValue(XElement child) =>
        !child.HasAttributes && !child.HasElements && child.FirstNode is XText;

    /// <summary>A <c>set</c> or <c>table</c> after the item has been created would change a value the item has already read, and the reference refuses it.</summary>
    private static void RefuseAfterCreation(bool created, string what, XElement item)
    {
        if (created)
        {
            throw new InvalidDataException($"{XmlElementExtensions.Location(item)}: the item was created before its {what} element.");
        }
    }

    private static ItemKind ParseKind(string type, XElement element) =>
        type switch
        {
            "Weapon" => ItemKind.Weapon,
            "Armor" => ItemKind.Armor,
            "EtcItem" => ItemKind.EtcItem,
            _ => throw new InvalidDataException($"{XmlElementExtensions.Location(element)}: the item type {type} is not one the port knows."),
        };

    /// <summary>The skill type of a skill element. A skill with no type is <see cref="ItemSkillType.Normal"/>.</summary>
    private static ItemSkillType ParseSkillType(XElement skill) =>
        skill.Attribute("type")?.Value switch
        {
            null or "NORMAL" => ItemSkillType.Normal,
            "ON_ENCHANT_4" => ItemSkillType.OnEnchant4,
            "ON_UNEQUIP" => ItemSkillType.OnUnequip,
            "ON_CRITICAL_SKILL" => ItemSkillType.OnCriticalSkill,
            "ON_MAGIC_SKILL" => ItemSkillType.OnMagicSkill,
            var other => throw new InvalidDataException($"{XmlElementExtensions.Location(skill)}: the skill type {other} is not one the port knows."),
        };
}
