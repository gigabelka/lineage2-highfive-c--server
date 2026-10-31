#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/Formulas.java (the global calculations of the combat: the regeneration, the damage, the critical and the hit, the shield, the effects and the traits). The parts that read the castles, forts, clan halls, festivals, sieges, cubics, karma and the messages to the client are not ported here; see docs/combat-and-formulas.md (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Items;

namespace L2.GameServer.Stats;

/// <summary>What a shield did to an attack: nothing, a block, or a perfect block that turns the damage into 1.</summary>
public enum ShieldDefence : byte
{
    Failed = 0,
    Succeeded = 1,
    PerfectBlock = 2,
}

/// <summary>
/// The combat formulas, as pure functions of the creatures and the skill. A formula that the reference writes with a message to the client returns its
/// outcome and leaves the message to the caller; the messages come with the packet layer.
/// </summary>
public static partial class Formulas
{
    /// <summary>The distance in units within which a melee attack reaches. A skill with a longer cast range is not a melee skill.</summary>
    private const int MeleeAttackRange = 40;

    /// <summary>The class multiplier of a table for a creature, or 1 for a creature with no class, as the reference's arrays would give for a monster.</summary>
    private static float Balance(ClassBalanceKey key, Creature creature) =>
        creature.BalanceClassId is { } classId ? creature.Combat.ClassBalance.Multiplier(key, classId) : 1f;

    /// <summary>
    /// Whether the creature attacks with a ranged weapon in its hand, the way the reference's <c>getActiveWeaponItem()</c> of a bow or a crossbow reads.
    /// A creature with no weapon in its hand is never ranged, whatever its base attack type says.
    /// </summary>
    private static bool HasRangedWeapon(Creature creature) => creature.HasActiveWeapon && creature.AttackType.IsRanged();

    /// <summary>
    /// The penalty of a monster that is two or more levels above its attacker, by the step of the level difference. The reference applies it to
    /// monsters that are not raids and are at least the minimum level.
    /// </summary>
    private static bool LevelPenaltyApplies(Creature attacker, Creature target, out int levelDifference)
    {
        levelDifference = 0;
        if (!target.IsAttackable || target.IsRaid || target.Level < attacker.Combat.Rules.MinNpcLevelForDmgPenalty || attacker is not Player player)
        {
            return false;
        }

        if (target.Level - player.Level < 2)
        {
            return false;
        }

        levelDifference = target.Level - player.Level - 1;
        return true;
    }
}
