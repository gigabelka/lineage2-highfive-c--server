#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/PlayerConfig.java, NpcConfig.java and GeneralConfig.java (the values the combat formulas read, with the keys of Player.ini, NPC.ini and General.ini) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using L2.Commons.Config;

namespace L2.GameServer.Stats;

/// <summary>
/// The settings the combat formulas read. Each one is a key of the merged configuration, and the defaults are the reference's. The percentages are
/// divided by a hundred here, as the reference divides them when it loads them, so a formula multiplies by the value it gets.
/// </summary>
public sealed record CombatRules(
    double HpRegenMultiplier,
    double MpRegenMultiplier,
    double CpRegenMultiplier,
    double RaidHpRegenMultiplier,
    double RaidMpRegenMultiplier,
    double RaidPDefenceMultiplier,
    double RaidMDefenceMultiplier,
    double RaidPAttackMultiplier,
    double RaidMAttackMultiplier,
    bool RandomizeAutoAttackDamage,
    bool RandomizePhysicalSkillDamage,
    bool RandomizeMagicalSkillDamage,
    bool ShieldBlocks,
    int PerfectShieldBlockRate,
    bool MagicFailures,
    bool CancelCast,
    bool CancelBow,
    bool CalculateMagicSuccessBySkillMagicLevel,
    bool DebuffDurationUsesResists,
    bool EnableFallingDamage,
    int MinNpcLevelForDmgPenalty,
    int MinNpcLevelForMagicPenalty,
    float[] NpcDmgPenalty,
    float[] NpcCritDmgPenalty,
    float[] NpcSkillDmgPenalty,
    float[] NpcSkillChancePenalty,
    int MaxPAtk,
    int MaxMAtk,
    int MaxPCritRate,
    int MaxMAtkSpeed,
    int MaxEvasion,
    int MaxMCritRate,
    bool DistanceBowDamage)
{
    /// <summary>Reads the values from <c>Player.ini</c>, <c>NPC.ini</c> and <c>General.ini</c>, with the reference's defaults for a missing key.</summary>
    /// <exception cref="InvalidDataException">A penalty list has a value that is not a number.</exception>
    public static CombatRules From(IniConfigReader player, IniConfigReader npc, IniConfigReader general)
    {
        // The reference reads the cancel options from one key: "cast", "bow" or "all".
        var cancelByHit = player.GetString("AltGameCancelByHit", "Cast");
        return new CombatRules(
            HpRegenMultiplier: player.GetDouble("HpRegenMultiplier", 100) / 100,
            MpRegenMultiplier: player.GetDouble("MpRegenMultiplier", 100) / 100,
            CpRegenMultiplier: player.GetDouble("CpRegenMultiplier", 100) / 100,
            RaidHpRegenMultiplier: npc.GetDouble("RaidHpRegenMultiplier", 100) / 100,
            RaidMpRegenMultiplier: npc.GetDouble("RaidMpRegenMultiplier", 100) / 100,
            RaidPDefenceMultiplier: npc.GetDouble("RaidPDefenceMultiplier", 100) / 100,
            RaidMDefenceMultiplier: npc.GetDouble("RaidMDefenceMultiplier", 100) / 100,
            RaidPAttackMultiplier: npc.GetDouble("RaidPAttackMultiplier", 100) / 100,
            RaidMAttackMultiplier: npc.GetDouble("RaidMAttackMultiplier", 100) / 100,
            RandomizeAutoAttackDamage: player.GetBool("RandomizeAutoAttackDamage", true),
            RandomizePhysicalSkillDamage: player.GetBool("RandomizePhysicalSkillDamage", true),
            RandomizeMagicalSkillDamage: player.GetBool("RandomizeMagicalSkillDamage", true),
            ShieldBlocks: player.GetBool("AltShieldBlocks", false),
            PerfectShieldBlockRate: player.GetInt("AltPerfectShieldBlockRate", 10),
            MagicFailures: player.GetBool("MagicFailures", true),
            CancelCast: cancelByHit.Equals("cast", StringComparison.OrdinalIgnoreCase) || cancelByHit.Equals("all", StringComparison.OrdinalIgnoreCase),
            CancelBow: cancelByHit.Equals("bow", StringComparison.OrdinalIgnoreCase) || cancelByHit.Equals("all", StringComparison.OrdinalIgnoreCase),
            CalculateMagicSuccessBySkillMagicLevel: player.GetBool("CalculateMagicSuccessBySkillMagicLevel", true),
            DebuffDurationUsesResists: general.GetBool("DebuffDurationUsesResists", true),
            EnableFallingDamage: general.GetBool("EnableFallingDamage", true),
            MinNpcLevelForDmgPenalty: npc.GetInt("MinNPCLevelForDmgPenalty", 78),
            MinNpcLevelForMagicPenalty: npc.GetInt("MinNPCLevelForMagicPenalty", 78),
            NpcDmgPenalty: FloatList(npc, "DmgPenaltyForLvLDifferences", "0.7, 0.6, 0.6, 0.55"),
            NpcCritDmgPenalty: FloatList(npc, "CritDmgPenaltyForLvLDifferences", "0.75, 0.65, 0.6, 0.58"),
            NpcSkillDmgPenalty: FloatList(npc, "SkillDmgPenaltyForLvLDifferences", "0.8, 0.7, 0.65, 0.62"),
            NpcSkillChancePenalty: FloatList(npc, "SkillChancePenaltyForLvLDifferences", "2.5, 3.0, 3.25, 3.5"),
            MaxPAtk: player.GetInt("MaxPAtk", 999999),
            MaxMAtk: player.GetInt("MaxMAtk", 999999),
            MaxPCritRate: player.GetInt("MaxPCritRate", 500),
            MaxMAtkSpeed: player.GetInt("MaxMAtkSpeed", 1999),
            MaxEvasion: player.GetInt("MaxEvasion", 250),
            MaxMCritRate: player.GetInt("MaxMCritRate", 200),
            DistanceBowDamage: player.GetBool("DistanceBowDamage", false));
    }

    /// <summary>
    /// The penalty of a level step. The reference's table is indexed by the level difference and the last entry serves every larger difference.
    /// </summary>
    public static float StepValue(float[] table, int levelDifference) =>
        levelDifference >= table.Length ? table[^1] : table[levelDifference];

    /// <summary>A comma-separated list of numbers, read as the reference reads it: each value is a single-precision float.</summary>
    private static float[] FloatList(IniConfigReader reader, string key, string defaultValue) =>
        reader.GetString(key, defaultValue)
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(value => float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                ? number
                : throw new InvalidDataException($"{key} has a value '{value}' that is not a number."))
            .ToArray();
}
