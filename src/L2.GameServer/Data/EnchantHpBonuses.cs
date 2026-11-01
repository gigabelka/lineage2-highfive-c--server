#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/EnchantItemHPBonusData.java (the HP an enchanted piece of armour adds, by grade and enchant level, and the full armour's modifier) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Xml;
using L2.GameServer.Items;

namespace L2.GameServer.Data;

/// <summary>
/// The HP table of <c>stats/enchantHPBonus.xml</c>: for each grade, the bonus an enchanted piece of armour adds, one entry per enchant level. A full
/// armour's bonus is multiplied by 1.5, as the reference multiplies it. The table does not itself attach the function to the items; the item templates do
/// that (see <c>ItemTemplates</c>).
/// </summary>
public sealed class EnchantHpBonuses
{
    /// <summary>The reference's modifier for a full armour's enchant HP.</summary>
    private const double FullArmorModifier = 1.5;

    private readonly IReadOnlyDictionary<ItemGrade, IReadOnlyList<int>> _bonuses;

    private EnchantHpBonuses(IReadOnlyDictionary<ItemGrade, IReadOnlyList<int>> bonuses)
    {
        _bonuses = bonuses;
    }

    /// <summary>An empty table, which gives no bonus. The shipped datapack has one, and a test without a datapack needs none.</summary>
    public static EnchantHpBonuses Empty { get; } = new(new Dictionary<ItemGrade, IReadOnlyList<int>>());

    /// <summary>The number of grades the table holds.</summary>
    public int Count => _bonuses.Count;

    /// <summary>
    /// The HP the item's enchant level adds, or zero for an item that is not enchanted, a grade the table does not hold, or a piece of armour the table
    /// has no row for.
    /// </summary>
    public int BonusOf(ItemInstance item)
    {
        if (item.EnchantLevel <= 0 || !_bonuses.TryGetValue(item.Template.Grade, out var values) || values.Count == 0)
        {
            return 0;
        }

        var bonus = values[Math.Min(item.EnchantLevel, values.Count) - 1];
        return item.Template.BodyPart == BodyPart.FullArmor ? (int)(bonus * FullArmorModifier) : bonus;
    }

    /// <summary>Reads the table.</summary>
    /// <exception cref="InvalidDataException">The file is malformed, a grade is defined twice, or a bonus is not a whole number.</exception>
    public static EnchantHpBonuses Load(string file)
    {
        var root = DatapackXml.Load(file).Root ?? throw new InvalidDataException($"{file} has no root element.");
        var bonuses = new Dictionary<ItemGrade, IReadOnlyList<int>>();
        foreach (var element in root.Elements("enchantHP"))
        {
            var gradeName = element.StringAttribute("grade");
            var grade = ItemGrades.Parse(gradeName);
            var values = new List<int>();
            foreach (var bonus in element.Elements("bonus"))
            {
                if (!int.TryParse(bonus.Value.Trim(), out var value))
                {
                    throw new InvalidDataException($"{file}: the {gradeName} bonus '{bonus.Value}' is not a whole number.");
                }

                values.Add(value);
            }

            if (!bonuses.TryAdd(grade, values))
            {
                throw new InvalidDataException($"{file}: the grade {gradeName} is defined twice.");
            }
        }

        return new EnchantHpBonuses(bonuses);
    }
}
