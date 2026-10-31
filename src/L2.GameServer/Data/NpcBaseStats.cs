#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/NpcData.java (the stats block of a monster: its characteristics, vitals, attack, defence, attribute and speed) and entity/actor/templates/NpcTemplate.java (the getters that read them) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml;
using System.Xml.Linq;
using L2.GameServer.Items;
using L2.GameServer.Stats;

namespace L2.GameServer.Data;

/// <summary>
/// The base values of a monster, read from the <c>stats</c> block of its template. A walk or run speed of zero or less is read as 0.1, as the reference
/// does, so a monster that is given no speed still moves. The shield and the reuse of the template are read where the formulas use them.
/// </summary>
public sealed class NpcBaseStats : CreatureBaseStats
{
    private readonly double _hpMax;
    private readonly double _mpMax;
    private readonly double _hpRegen;
    private readonly double _mpRegen;
    private readonly double _physicalAttack;
    private readonly double _magicalAttack;
    private readonly double _physicalDefence;
    private readonly double _magicalDefence;
    private readonly int _critical;
    private readonly int _attackSpeed;
    private readonly int _attackRange;
    private readonly int _randomDamage;
    private readonly WeaponType _attackType;
    private readonly int _shieldDefence;
    private readonly int _shieldRate;
    private readonly double _walkSpeed;
    private readonly double _runSpeed;
    private readonly double _swimWalkSpeed;
    private readonly double _swimRunSpeed;
    private readonly int[] _elementPower;
    private readonly int[] _elementResistance;

    private NpcBaseStats(
        int[] characteristics,
        double[] vitals,
        double[] attack,
        int[] attackInts,
        double[] defence,
        int[] shield,
        WeaponType attackType,
        double[] speeds,
        int[] elementPower,
        int[] elementResistance)
    {
        Strength = characteristics[0];
        Intelligence = characteristics[1];
        Dexterity = characteristics[2];
        Wittiness = characteristics[3];
        Constitution = characteristics[4];
        Mentality = characteristics[5];
        _hpMax = vitals[0];
        _hpRegen = vitals[1];
        _mpMax = vitals[2];
        _mpRegen = vitals[3];
        _physicalAttack = attack[0];
        _magicalAttack = attack[1];
        _randomDamage = attackInts[0];
        _critical = attackInts[1];
        _attackSpeed = attackInts[2];
        _attackRange = attackInts[3];
        _attackType = attackType;
        _physicalDefence = defence[0];
        _magicalDefence = defence[1];
        _shieldDefence = shield[0];
        _shieldRate = shield[1];
        _walkSpeed = speeds[0];
        _runSpeed = speeds[1];
        _swimWalkSpeed = speeds[2];
        _swimRunSpeed = speeds[3];
        _elementPower = elementPower;
        _elementResistance = elementResistance;
    }

    public override int Strength { get; }

    public override int Dexterity { get; }

    public override int Constitution { get; }

    public override int Intelligence { get; }

    public override int Wittiness { get; }

    public override int Mentality { get; }

    /// <summary>A monster's HP is its template's, whatever its level: the level has no curve.</summary>
    public override double HpMax(int level) => _hpMax;

    public override double MpMax(int level) => _mpMax;

    /// <summary>A monster has no CP.</summary>
    public override double CpMax(int level) => 0;

    public override double HpRegen(int level) => _hpRegen;

    public override double MpRegen(int level) => _mpRegen;

    public override double CpRegen(int level) => 0;

    public override double PAtk => _physicalAttack;

    public override double MAtk => _magicalAttack;

    public override double PDef => _physicalDefence;

    public override double MDef => _magicalDefence;

    public override int CriticalRate => _critical;

    public override int PAtkSpd => _attackSpeed;

    /// <summary>A monster's magical attack speed is the reference's default of 333, which its template does not write.</summary>
    public override int MAtkSpd => 333;

    public override int AtkRange => _attackRange;

    public override int RndDam => _randomDamage;

    public override WeaponType AttackType => _attackType;

    public override int ShieldDef => _shieldDefence;

    public override int ShieldRate => _shieldRate;

    public override double WalkSpeed => _walkSpeed;

    public override double RunSpeed => _runSpeed;

    public override double SwimWalkSpeed => _swimWalkSpeed;

    public override double SwimRunSpeed => _swimRunSpeed;

    public override int ElementPower(int element) => ElementValue(_elementPower, element);

    public override int ElementResistance(int element) => ElementValue(_elementResistance, element);

    /// <summary>Reads the stats block of a monster's template.</summary>
    /// <exception cref="InvalidDataException">A value is not a number, or an attack type is not a weapon class.</exception>
    public static NpcBaseStats From(NpcTemplate template)
    {
        var source = template.Source;
        var stats = source.Element("stats") ?? new XElement("stats");
        var vitals = stats.Element("vitals") ?? new XElement("vitals");
        var attack = stats.Element("attack") ?? new XElement("attack");
        var defence = stats.Element("defence") ?? new XElement("defence");
        var speed = stats.Element("speed") ?? new XElement("speed");
        var attributes = stats.Element("attribute") ?? new XElement("attribute");

        return new NpcBaseStats(
            characteristics:
            [
                Int(stats, "str", template.Id),
                Int(stats, "int", template.Id),
                Int(stats, "dex", template.Id),
                Int(stats, "wit", template.Id),
                Int(stats, "con", template.Id),
                Int(stats, "men", template.Id),
            ],
            vitals:
            [
                Double(vitals, "hp", template.Id),
                Double(vitals, "hpRegen", template.Id),
                Double(vitals, "mp", template.Id),
                Double(vitals, "mpRegen", template.Id),
            ],
            attack: [Double(attack, "physical", template.Id), Double(attack, "magical", template.Id)],
            attackInts:
            [
                Int(attack, "random", template.Id),
                Int(attack, "critical", template.Id),
                Int(attack, "attackSpeed", template.Id),
                Int(attack, "range", template.Id),
            ],
            defence: [Double(defence, "physical", template.Id), Double(defence, "magical", template.Id)],
            shield: [Int(defence, "shield", template.Id), Int(defence, "shieldRate", template.Id)],
            attackType: AttackTypeOf(attack, template.Id),
            speeds:
            [
                Ground(speed.Element("walk"), template.Id),
                Ground(speed.Element("run"), template.Id),
                Double(speed.Element("walk") ?? new XElement("walk"), "swim", template.Id),
                Double(speed.Element("run") ?? new XElement("run"), "swim", template.Id),
            ],
            elementPower: ElementsOf(attributes.Element("attack"), template.Id, attackElement: true),
            elementResistance: ElementsOf(attributes.Element("defence"), template.Id, attackElement: false));
    }

    /// <summary>The walk or run speed on the ground. A value of zero or less is read as 0.1, as the reference reads it.</summary>
    private static double Ground(XElement? element, int templateId)
    {
        var value = element is null ? 0 : Double(element, "ground", templateId);
        return value <= 0 ? 0.1 : value;
    }

    /// <summary>The attack type of the template. A template with no type has none, and the reference's name must be a weapon class.</summary>
    private static WeaponType AttackTypeOf(XElement attack, int templateId)
    {
        var text = attack.Attribute("type")?.Value;
        if (text is null)
        {
            return WeaponType.None;
        }

        return Enum.TryParse<WeaponType>(text, ignoreCase: true, out var type)
            ? type
            : throw new InvalidDataException($"NPC {templateId} has the attack type '{text}', which is not a weapon class.");
    }

    /// <summary>
    /// The six element values of a template. The attack block names an element with its type, and the defence block names each one with an attribute;
    /// an element the block does not name is 0, as the reference's default is.
    /// </summary>
    private static int[] ElementsOf(XElement? block, int templateId, bool attackElement)
    {
        var values = new int[6];
        if (block is null)
        {
            return values;
        }

        if (attackElement)
        {
            var element = ElementNumber(block.Attribute("type")?.Value);
            if (element is { } number)
            {
                values[number] = Int(block, "value", templateId);
            }

            return values;
        }

        string[] names = ["fire", "water", "wind", "earth", "holy", "dark"];
        for (var index = 0; index < names.Length; index++)
        {
            values[index] = Int(block, names[index], templateId);
        }

        return values;
    }

    private static int? ElementNumber(string? name) => name?.ToUpperInvariant() switch
    {
        "FIRE" => Elements.Fire,
        "WATER" => Elements.Water,
        "WIND" => Elements.Wind,
        "EARTH" => Elements.Earth,
        "HOLY" => Elements.Holy,
        "DARK" => Elements.Dark,
        _ => null,
    };

    private static int ElementValue(int[] values, int element) =>
        element is >= Elements.Fire and <= Elements.Dark ? values[element] : 0;

    /// <summary>An attribute that is missing counts as zero, as the reference reads an absent attribute.</summary>
    private static int Int(XElement element, string name, int templateId) =>
        element.Attribute(name) is { } value ? ParseNumber(() => XmlConvert.ToInt32(value.Value), value.Value, name, templateId) : 0;

    private static double Double(XElement element, string name, int templateId) =>
        element.Attribute(name) is { } value ? ParseNumber(() => XmlConvert.ToDouble(value.Value), value.Value, name, templateId) : 0;

    private static T ParseNumber<T>(Func<T> parse, string text, string name, int templateId)
    {
        try
        {
            return parse();
        }
        catch (FormatException)
        {
            throw new InvalidDataException($"NPC {templateId} has the {name} value '{text}', which is not a number.");
        }
    }
}
