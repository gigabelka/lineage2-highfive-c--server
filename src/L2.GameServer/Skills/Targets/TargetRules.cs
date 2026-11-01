#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/skill/Skill.java (checkForAreaOffensiveSkills, addCharacter and addSummon) and java/org/l2jmobius/gameserver/entity/actor/Player.java (checkPvpSkill, isInPartyWith and isInClanWith) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Effects;
using L2.GameServer.Groups;
using L2.GameServer.World;

namespace L2.GameServer.Skills.Targets;

/// <summary>
/// The checks that the target handlers share: who acts for whom, who is in whose party or clan, and whether a skill may reach a target. The reference
/// also reads the zones, the duels, the sieges, the Olympiad, the alliances, the observers, the events and the PvP flag here. The port has none of those
/// yet, so each check takes the value they give when they are absent. The gaps are named where they are met.
/// </summary>
internal static class TargetRules
{
    /// <summary>
    /// Whether the caster stands in an arena: a PVP zone that is not a siege zone. No zone is loaded before M7, so no creature stands in one, and the
    /// arena branches of the reference never apply.
    /// </summary>
    public static bool InArena => false;

    /// <summary>The player a world object acts for: a player itself, or the owner of a summon. Null for anything else.</summary>
    public static Player? PlayerOf(WorldObject obj) => obj switch
    {
        Player player => player,
        Summon summon => summon.Owner,
        _ => null,
    };

    /// <summary>The party of a world object. A summon is in its owner's party.</summary>
    public static Party? PartyOf(WorldObject obj) => PlayerOf(obj)?.Party;

    /// <summary>The clan of a world object, 0 for none. A summon is in its owner's clan.</summary>
    public static int ClanIdOf(WorldObject obj) => PlayerOf(obj)?.ClanId ?? 0;

    /// <summary>
    /// Whether two objects are in the same party. The reference compares the leaders, and each player has one party object, so the objects are compared.
    /// </summary>
    public static bool IsInPartyWith(WorldObject a, WorldObject b)
    {
        var party = PartyOf(a);
        return party is not null && party == PartyOf(b);
    }

    /// <summary>Whether two objects are in the same clan. Two objects with no clan are not.</summary>
    public static bool IsInClanWith(WorldObject a, WorldObject b)
    {
        var clanId = ClanIdOf(a);
        return clanId != 0 && clanId == ClanIdOf(b);
    }

    /// <summary>
    /// The reference's Skill.addCharacter: whether the target is in the radius of the caster, with the death state asked for. A radius of zero or less
    /// is no radius, so every target with that death state passes.
    /// </summary>
    public static bool AddCharacter(Creature caster, Creature target, int radius, bool isDead)
    {
        if (isDead != target.IsDead)
        {
            return false;
        }

        return radius <= 0 || WorldRange.IsInRange(radius, caster, target);
    }

    /// <summary>
    /// The reference's Skill.addSummon: the summon of the owner when it passes <see cref="AddCharacter"/>, or null. The caller adds the result to its targets.
    /// </summary>
    public static Summon? AddSummon(Creature caster, Player owner, int radius, bool isDead) =>
        owner.Summon is { } summon && AddCharacter(caster, summon, radius, isDead) ? summon : null;

    /// <summary>
    /// The reference's Skill.checkForAreaOffensiveSkills: whether an area or aura skill of the caster may reach the target. The dead, the caster itself, the
    /// members of the caster's party, the clan mates of a player caster and the players a player cannot harm are left out. A monster does not hit a
    /// monster. The observer, auto-play, siege, event and peace-zone branches of the reference are not ported, because the states they read do not exist yet.
    /// </summary>
    public static bool CheckForAreaOffensiveSkills(Creature caster, Creature? target, Skill skill, bool sourceInArena)
    {
        if (target is null || target.IsDead || target == caster)
        {
            return false;
        }

        var player = PlayerOf(caster);
        var targetPlayer = PlayerOf(target);
        if (player is null)
        {
            // A monster does not hit a monster.
            return targetPlayer is not null || !target.IsAttackable || !caster.IsAttackable;
        }

        if (targetPlayer is null)
        {
            return true;
        }

        if (targetPlayer == caster || targetPlayer == player)
        {
            return false;
        }

        if (IsInPartyWith(player, targetPlayer))
        {
            return false;
        }

        if (sourceInArena)
        {
            return true;
        }

        return !IsInClanWith(player, targetPlayer) && CheckPvpSkill(player, targetPlayer, skill);
    }

    /// <summary>
    /// The reference's Player.checkPvpSkill: whether a skill of the player may act on the target. A skill that is not harmful reaches anyone. A harmful
    /// skill does not reach a player of the caster's party or clan, nor a player with no karma. The reference also weighs the duel, the Olympiad, the
    /// peace and PvP zones, the siege, the alliance, the Ctrl key and the PvP flag, which are not ported: the PvP flag comes with O1 and is always
    /// absent, so karma is the only sign of a player that a harmful skill may reach.
    /// </summary>
    public static bool CheckPvpSkill(Player caster, WorldObject target, Skill skill)
    {
        if (target is not Playable || !(skill.IsDebuff || skill.HasEffectType(EffectType.StealAbnormal) || skill.HasNegativeEffect))
        {
            return true;
        }

        var targetPlayer = PlayerOf(target);
        if (targetPlayer is null || caster == target)
        {
            return false;
        }

        // A PvP-only skill reaches a player with a PvP flag or karma. Without the flag, karma is the only way in.
        if (skill.IsPvPOnly && targetPlayer.Karma == 0)
        {
            return false;
        }

        if (IsInPartyWith(caster, targetPlayer) || IsInClanWith(caster, targetPlayer))
        {
            return false;
        }

        return targetPlayer.Karma > 0;
    }
}
