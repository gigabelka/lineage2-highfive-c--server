#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/HennaData.java and entity/item/Henna.java (the load of hennaList.xml into a table keyed
// by the henna's dye id, with its attributes, its fees and the classes that may wear it) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Data;

/// <summary>
/// One henna (the High Five symbol) of <c>hennaList.xml</c>: its dye id and name, the dye item that draws it, the level it needs, the six attribute bonuses it
/// gives, the dyes it costs to wear and the dyes it gives back when it is removed, and the classes that may wear it.
/// </summary>
public sealed record Henna(
    int DyeId,
    string DyeName,
    int DyeItemId,
    int DyeLevel,
    int Strength,
    int Constitution,
    int Dexterity,
    int Intelligence,
    int Mentality,
    int Wittiness,
    int WearCount,
    long WearFee,
    int CancelCount,
    long CancelFee,
    IReadOnlySet<int> ClassIds)
{
    /// <summary>Whether the class may wear the henna. The reference lists the classes that may, so a class the file does not name may not.</summary>
    public bool IsAllowedFor(int classId) => ClassIds.Contains(classId);

    /// <summary>The bonus the henna gives to one attribute.</summary>
    public int Bonus(BaseStat attribute) => attribute switch
    {
        BaseStat.Strength => Strength,
        BaseStat.Intelligence => Intelligence,
        BaseStat.Dexterity => Dexterity,
        BaseStat.Wittiness => Wittiness,
        BaseStat.Constitution => Constitution,
        BaseStat.Mentality => Mentality,
        _ => 0,
    };
}

/// <summary>The hennas of the datapack, keyed by dye id, in the file's order.</summary>
public sealed class Hennas
{
    /// <summary>The highest total bonus one attribute can reach from hennas, as the reference's <c>recalcHennaStats</c> caps it.</summary>
    public const int MaximumBonus = 5;

    private readonly IReadOnlyList<Henna> _order;
    private readonly IReadOnlyDictionary<int, Henna> _hennas;

    private Hennas(IReadOnlyList<Henna> order, IReadOnlyDictionary<int, Henna> hennas)
    {
        _order = order;
        _hennas = hennas;
    }

    /// <summary>The number of hennas.</summary>
    public int Count => _hennas.Count;

    /// <summary>Every henna, in the file's order.</summary>
    public IReadOnlyList<Henna> All => _order;

    /// <summary>The henna with the dye id, or null when the datapack has none.</summary>
    public Henna? Find(int dyeId) => _hennas.GetValueOrDefault(dyeId);

    /// <summary>The hennas the class may wear, in the file's order.</summary>
    public IReadOnlyList<Henna> AllowedFor(int classId) => _order.Where(henna => henna.IsAllowedFor(classId)).ToList();

    /// <summary>Reads the henna file.</summary>
    /// <exception cref="InvalidDataException">The file is malformed, or a dye id is defined twice.</exception>
    public static Hennas Load(string file)
    {
        var root = DatapackXml.Load(file).Root ?? throw new InvalidDataException($"{file} has no root element.");
        var order = new List<Henna>();
        var byId = new Dictionary<int, Henna>();
        foreach (var element in root.Elements("henna"))
        {
            var stats = element.Element("stats");
            var wear = element.Element("wear");
            var cancel = element.Element("cancel");
            var henna = new Henna(
                element.IntAttribute("dyeId"),
                element.StringAttribute("dyeName"),
                element.IntAttribute("dyeItemId"),
                element.IntAttribute("dyeLevel"),
                stats?.IntAttribute("str") ?? 0,
                stats?.IntAttribute("con") ?? 0,
                stats?.IntAttribute("dex") ?? 0,
                stats?.IntAttribute("int") ?? 0,
                stats?.IntAttribute("men") ?? 0,
                stats?.IntAttribute("wit") ?? 0,
                wear?.IntAttribute("count") ?? 0,
                wear?.IntAttribute("fee") ?? 0,
                cancel?.IntAttribute("count") ?? 0,
                cancel?.IntAttribute("fee") ?? 0,
                element.Elements("classId").Select(classId => int.TryParse(classId.Value.Trim(), out var id) ? id : 0).Where(id => id > 0).ToHashSet());
            if (!byId.TryAdd(henna.DyeId, henna))
            {
                throw new InvalidDataException($"{file}: henna dye id {henna.DyeId} is defined twice.");
            }

            order.Add(henna);
        }

        return new Hennas(order, byId);
    }
}
