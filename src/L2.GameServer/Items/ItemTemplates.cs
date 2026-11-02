#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/ItemData.java (the lookup of an item by its id over the item files, and the id, name, type and bodypart it returns) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;

namespace L2.GameServer.Items;

/// <summary>
/// The item templates of <c>stats/items</c>. The reference reads the <c>.xml</c> files at the top of that directory, and then, when
/// <c>CustomItemsLoad</c> is on, the files of its <c>custom</c> subdirectory, whose definitions replace the base ones with the same id. The port does
/// the same: the first lookup reads all of them once, through <see cref="ItemDocument"/>, which keeps every stat of every item, and the item layer takes
/// from it the fields it uses. An id the datapack does not define gives null.
/// </summary>
public sealed class ItemTemplates
{
    private const string CustomDirectory = "custom";

    private readonly string _directory;
    private readonly bool _loadCustomItems;
    private readonly object _gate = new();
    private Dictionary<int, ItemTemplate>? _items;

    /// <param name="directory">The directory that holds the item files, <c>data/stats/items</c>.</param>
    /// <param name="loadCustomItems">
    /// Whether the <c>custom</c> subdirectory replaces the base items. The shipped configuration turns it on, through <c>CustomItemsLoad</c> in
    /// <c>General.ini</c>.
    /// </param>
    /// <exception cref="DirectoryNotFoundException">The directory does not exist.</exception>
    public ItemTemplates(string directory, bool loadCustomItems = true)
    {
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"The item directory {directory} does not exist.");
        }

        _directory = directory;
        _loadCustomItems = loadCustomItems;
    }

    /// <summary>The number of items the datapack defines, after the files are read.</summary>
    public int Count => Items().Count;

    /// <summary>The template of an item, or null when the datapack does not define it.</summary>
    /// <exception cref="InvalidDataException">A file is malformed, or an item in it has a value the port does not know.</exception>
    public ItemTemplate? Find(int id) => id < 0 ? null : Items().GetValueOrDefault(id);

    private Dictionary<int, ItemTemplate> Items()
    {
        lock (_gate)
        {
            return _items ??= Load();
        }
    }

    /// <summary>
    /// Reads the base files, then the custom ones. A base id that two files define is refused. A custom definition replaces the base one, and two
    /// custom files may not define the same id.
    /// </summary>
    private Dictionary<int, ItemTemplate> Load()
    {
        var items = new Dictionary<int, ItemTemplate>();
        foreach (var file in Directory.EnumerateFiles(_directory, "*.xml").Order(StringComparer.Ordinal))
        {
            foreach (var item in ReadFile(file))
            {
                if (!items.TryAdd(item.Id, item))
                {
                    throw new InvalidDataException($"{file}: item {item.Id} is defined twice.");
                }
            }
        }

        var custom = Path.Combine(_directory, CustomDirectory);
        if (!_loadCustomItems || !Directory.Exists(custom))
        {
            return items;
        }

        var customIds = new HashSet<int>();
        foreach (var file in Directory.EnumerateFiles(custom, "*.xml").Order(StringComparer.Ordinal))
        {
            foreach (var item in ReadFile(file))
            {
                if (!customIds.Add(item.Id))
                {
                    throw new InvalidDataException($"{file}: item {item.Id} is defined twice among the custom items.");
                }

                items[item.Id] = item;
            }
        }

        return items;
    }

    private static List<ItemTemplate> ReadFile(string path) =>
        new ItemDocument(path).Read().Select(definition => ToTemplate(definition, path)).ToList();

    /// <summary>
    /// The fields of an item that the item layer reads, taken from its definition. The body part is the one its set names, or none. A weapon class the
    /// datapack names and the port does not know is none; the grade, the armour and the etc item classes read as the reference reads them.
    /// </summary>
    private static ItemTemplate ToTemplate(ItemDefinition definition, string path)
    {
        var set = definition.Set;
        var bodyPartName = set.Get("bodypart") ?? "none";
        var bodyPart = BodyParts.FromName(bodyPartName)
            ?? throw new InvalidDataException($"{path}: item {definition.Id} has the body part '{bodyPartName}', which is not one the port knows.");
        var weaponType = Enum.TryParse<WeaponType>(set.Get("weapon_type"), ignoreCase: true, out var parsed) ? parsed : WeaponType.None;
        var grade = ItemGrades.Parse(set.Get("crystal_type"));
        return new ItemTemplate(
            definition.Id,
            definition.Name,
            definition.Kind,
            bodyPart,
            Weight: set.GetInt("weight", 0),
            Grade: grade,
            Stackable: set.GetBool("is_stackable", false),
            EnchantEnabled: set.GetBool("enchant_enabled", false),
            WeaponType: weaponType,
            ArmorType: ArmorTypes.Parse(set.Get("armor_type")),
            EtcType: EtcItemTypes.Parse(set.Get("etcitem_type")),
            Handler: set.Get("handler") ?? string.Empty,
            SoulShots: set.GetInt("soulshots", 0),
            SpiritShots: set.GetInt("spiritshots", 0),
            Funcs: WithEnchantHp(definition.Kind, bodyPart, grade, definition.Funcs),
            IsMagicWeapon: set.GetBool("is_magic_weapon", false),
            Enchant4Skill: set.Get("enchant4_skill") ?? string.Empty,
            DefaultAction: ItemActionTypes.Parse(set.Get("default_action")),
            ImmediateEffect: set.GetBool("immediate_effect", false),
            ExImmediateEffect: set.GetBool("ex_immediate_effect", false),
            QuestItem: set.GetBool("is_questitem", false),
            Tradable: set.GetBool("is_tradable", true),
            Depositable: set.GetBool("is_depositable", true),
            ItemSkills: ReadItemSkills(set.Get("item_skill"), path, definition.Id),
            ExtractableItems: definition.CapsuledItems,
            Conditions: definition.Conditions,
            ExtractableCountMin: set.GetInt("extractableCountMin", 0),
            ExtractableCountMax: set.GetInt("extractableCountMax", 0),
            ElementEnabled: set.GetBool("element_enabled", false),
            BaseElements: BaseElementsOf(definition.Funcs),
            CrystalType: set.Get("crystal_type") ?? string.Empty,
            Freightable: set.GetBool("is_freightable", false),
            ReuseDelayMs: set.GetInt("reuse_delay", 0),
            SharedReuseGroup: set.GetInt("shared_reuse_group", 0));
    }

    /// <summary>
    /// The elemental attributes the item's <c>stats</c> block gives it, as the reference's <c>ItemTemplate.attach</c> records them: a <c>firePower</c> or a
    /// <c>fireRes</c> function holds the fire attribute, and the six elements are read the same way. A second function of an element replaces the value of
    /// the first, as the reference's <c>setElementals</c> does, and keeps its place.
    /// </summary>
    private static List<Elemental> BaseElementsOf(IReadOnlyList<FuncTemplate> funcs)
    {
        List<Elemental>? elements = null;
        foreach (var func in funcs)
        {
            var element = func.Stat switch
            {
                "firePower" or "fireRes" => Stats.Elements.Fire,
                "waterPower" or "waterRes" => Stats.Elements.Water,
                "windPower" or "windRes" => Stats.Elements.Wind,
                "earthPower" or "earthRes" => Stats.Elements.Earth,
                "holyPower" or "holyRes" => Stats.Elements.Holy,
                "darkPower" or "darkRes" => Stats.Elements.Dark,
                _ => Stats.Elements.None,
            };
            if (element == Stats.Elements.None)
            {
                continue;
            }

            elements ??= [];
            if (elements.Find(record => record.Element == element) is { } existing)
            {
                existing.Value = (int)func.Value;
            }
            else
            {
                elements.Add(new Elemental(element, (int)func.Value));
            }
        }

        return elements ?? [];
    }

    /// <summary>
    /// The skills of an item's <c>skills</c> block, as the item reader writes them under the <c>item_skill</c> key: <c>id-level</c> references separated by
    /// semicolons. A reference that is not an id and a level is refused, as the port refuses every value it cannot read.
    /// </summary>
    private static List<ItemSkillRef> ReadItemSkills(string? value, string path, int itemId)
    {
        if (string.IsNullOrEmpty(value))
        {
            return [];
        }

        var skills = new List<ItemSkillRef>();
        foreach (var reference in value.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = reference.Split('-', 2);
            if (parts.Length != 2 || !int.TryParse(parts[0], out var id) || !int.TryParse(parts[1], out var level))
            {
                throw new InvalidDataException($"{path}: item {itemId} has the skill reference '{reference}', which is not id-level.");
            }

            skills.Add(new ItemSkillRef(id, level));
        }

        return skills;
    }

    /// <summary>
    /// The reference's <c>EnchantItemHPBonusData</c> gives every graded piece of armour an enchant HP function, on the head, the chest, the legs, the feet,
    /// the gloves, the back, the full armour, the underwear, the left hand (a shield) and the belt; the reference attaches it there at the end of the
    /// grade table's load, and the port attaches it here. The function adds nothing until the item is enchanted.
    /// </summary>
    private static IReadOnlyList<FuncTemplate> WithEnchantHp(ItemKind kind, BodyPart bodyPart, ItemGrade grade, IReadOnlyList<FuncTemplate> funcs)
    {
        if (kind != ItemKind.Armor || grade == ItemGrade.None || !GivesEnchantHp(bodyPart))
        {
            return funcs;
        }

        return [.. funcs, new FuncTemplate("enchanthp", "maxHp", -1, 0, null, null)];
    }

    private static bool GivesEnchantHp(BodyPart bodyPart) => bodyPart is BodyPart.Chest or BodyPart.Feet or BodyPart.Gloves or BodyPart.Head
        or BodyPart.Legs or BodyPart.Back or BodyPart.FullArmor or BodyPart.Underwear or BodyPart.LHand or BodyPart.Belt;
}
