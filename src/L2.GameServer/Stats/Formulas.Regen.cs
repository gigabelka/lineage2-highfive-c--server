#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/Formulas.java (getRegeneratePeriod, calcHpRegen, calcMpRegen and calcCpRegen, without the festival, the siege, the residences and the Mother Tree) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;

namespace L2.GameServer.Stats;

public static partial class Formulas
{
    /// <summary>The regeneration tick, in milliseconds: 3 seconds for a creature.</summary>
    public const int HpRegeneratePeriod = 3000;

    /// <summary>
    /// The HP regeneration of a creature per tick: its base, times the level modifier and the constitution for a character, through its
    /// <c>REGENERATE_HP_RATE</c> calculator, times the raid or character multiplier and the posture. The base is at least 1 before the calculator runs.
    /// </summary>
    public static double CalcHpRegen(Creature creature)
    {
        var rules = creature.Combat.Rules;
        var init = creature.Base.HpRegen(creature.Level);
        var multiplier = creature.IsRaid ? rules.RaidHpRegenMultiplier : rules.HpRegenMultiplier;
        if (creature is Player)
        {
            multiplier *= PostureMultiplier(creature);
            init *= creature.LevelMod * creature.BaseBonus(BaseStat.Constitution);
        }

        return creature.CalcStat(Stat.RegenerateHpRate, Math.Max(1, init), null, null) * multiplier;
    }

    /// <summary>The MP regeneration of a creature per tick: the same shape as the HP's, with the mentality for a character.</summary>
    public static double CalcMpRegen(Creature creature)
    {
        var rules = creature.Combat.Rules;
        var init = creature.Base.MpRegen(creature.Level);
        var multiplier = creature.IsRaid ? rules.RaidMpRegenMultiplier : rules.MpRegenMultiplier;
        if (creature is Player)
        {
            multiplier *= PostureMultiplier(creature);
            init *= creature.LevelMod * creature.BaseBonus(BaseStat.Mentality);
        }

        return creature.CalcStat(Stat.RegenerateMpRate, Math.Max(1, init), null, null) * multiplier;
    }

    /// <summary>
    /// The CP regeneration of a character per tick: its base, times the level modifier and the constitution, through its calculator, times the CP
    /// multiplier and the posture alone.
    /// </summary>
    public static double CalcCpRegen(Player player)
    {
        var init = player.Base.CpRegen(player.Level) * player.LevelMod * player.BaseBonus(BaseStat.Constitution);
        var multiplier = player.Combat.Rules.CpRegenMultiplier * PostureMultiplier(player);
        return player.CalcStat(Stat.RegenerateCpRate, Math.Max(1, init), null, null) * multiplier;
    }

    /// <summary>
    /// The posture of a character: running is 0.7, standing still is 1.1, walking is 1. The reference's sitting, at 1.5, has no counterpart until a
    /// sitting state is ported.
    /// </summary>
    private static double PostureMultiplier(Creature creature)
    {
        if (!creature.IsMoving)
        {
            return 1.1;
        }

        return creature.IsRunning ? 0.7 : 1;
    }
}
