#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/HitConditionBonusData.java (the bonus of the place and the time an attack comes from, read from stats/hitConditionBonus.xml) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml;
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Data;

/// <summary>
/// The bonus, in per cent, that an attack gets from where it comes from: from above or below the target, at night, and from behind, the front or the
/// side of the target. The rain bonus is read, as the reference reads it, and never applied: the reference has no rain.
/// </summary>
public sealed class HitConditionBonus
{
    /// <summary>The height difference, in units, above which an attacker stands high, and below the negative of which it stands low.</summary>
    public const int HeightThreshold = 50;

    private HitConditionBonus(int back, int dark, int front, int high, int low, int rain, int side)
    {
        Back = back;
        Dark = dark;
        Front = front;
        High = high;
        Low = low;
        Rain = rain;
        Side = side;
    }

    public int Back { get; }

    public int Dark { get; }

    public int Front { get; }

    public int High { get; }

    public int Low { get; }

    /// <summary>Read and kept, as the reference keeps it. No attack ever gets it.</summary>
    public int Rain { get; }

    public int Side { get; }

    /// <summary>Reads <c>stats/hitConditionBonus.xml</c>.</summary>
    /// <exception cref="InvalidDataException">The file is malformed, or a bonus is missing.</exception>
    public static HitConditionBonus Load(string path)
    {
        var root = DatapackXml.Load(path).Root ?? throw new InvalidDataException($"{path} has no root element.");
        return new HitConditionBonus(
            Bonus(root, "back", path),
            Bonus(root, "dark", path),
            Bonus(root, "front", path),
            Bonus(root, "high", path),
            Bonus(root, "low", path),
            Bonus(root, "rain", path),
            Bonus(root, "side", path));
    }

    /// <summary>
    /// The multiplier of an attack's hit chance: 1 plus the bonuses of the place, as a fraction, and never below zero. The place is read from the
    /// height difference (the attacker's height minus the target's), whether it is night, and whether the attacker is behind, in front of, or to the
    /// side of the target.
    /// </summary>
    public double ConditionBonus(double heightDifference, bool isNight, bool isBehind, bool isInFront)
    {
        double mod = 100;
        if (heightDifference > HeightThreshold)
        {
            mod += High;
        }
        else if (heightDifference < -HeightThreshold)
        {
            mod += Low;
        }

        if (isNight)
        {
            mod += Dark;
        }

        if (isBehind)
        {
            mod += Back;
        }
        else if (isInFront)
        {
            mod += Front;
        }
        else
        {
            mod += Side;
        }

        return Math.Max(mod / 100, 0);
    }

    private static int Bonus(XElement root, string name, string path)
    {
        var element = root.Element(name) ?? throw new InvalidDataException($"{path} has no {name} bonus.");
        return XmlConvert.ToInt32(element.Attribute("val")?.Value ?? throw new InvalidDataException($"{path}: the {name} bonus has no val attribute."));
    }
}
