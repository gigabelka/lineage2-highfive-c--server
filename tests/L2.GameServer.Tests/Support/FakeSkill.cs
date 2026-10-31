using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Stats;

namespace L2.GameServer.Tests.Support;

/// <summary>
/// A skill for the formula tests: a plain physical melee skill with no element, no effect and no chance to roll. A test sets the members it needs with
/// the object initialiser, and the other members keep these defaults.
/// </summary>
internal sealed class FakeSkill : IFormulaSkill
{
    public double Power { get; init; }

    public bool IsMagic { get; init; }

    public bool IsDebuff { get; init; }

    public bool IsPassive { get; init; }

    public bool IsToggle { get; init; }

    public bool IsStatic { get; init; }

    public bool IsActive { get; init; } = true;

    public bool HasNegativeEffect { get; init; }

    public bool IgnoreShield { get; init; }

    public bool IsAbnormalInstant { get; init; }

    public int CastRange { get; init; } = 40;

    public int Element { get; init; } = -1;

    public int ElementPower { get; init; }

    public int MagicLevel { get; init; }

    public double LvlBonusRate { get; init; }

    public int ActivateRate { get; init; } = 50;

    public double MinChance { get; init; } = 10;

    public double MaxChance { get; init; } = 90;

    public BaseStat? BasicProperty { get; init; }

    public double BlowChance { get; init; } = 50;

    public double BaseCritRate { get; init; } = 10;

    public TraitType TraitType { get; init; } = TraitType.None;

    public int AbnormalTime { get; init; } = 30;

    public double GetPower(bool isPvP, bool isPvE) => Power;

    public double GetPower(Creature? attacker, Creature? target, bool isPvP, bool isPvE) => Power;
}
