#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/targets/Clan.java, ClanMember.java and CorpseClan.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.World;

namespace L2.GameServer.Skills.Targets;

/// <summary>
/// For a playable creature: the caster, its summon, and the online players of its clan with their summons, within the affect range of the caster. For a
/// monster: the monster and the monsters of its clans within its cast range. The reference's alliance and command channel are not ported.
/// </summary>
internal sealed class ClanTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.Clan;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, onlyFirst, _, _) = request;
        var targets = new List<WorldObject>();
        if (caster.IsPlayable)
        {
            var player = TargetRules.PlayerOf(caster);
            if (player is null)
            {
                return targets;
            }

            targets.Add(player);
            if (onlyFirst)
            {
                return targets;
            }

            var radius = skill.AffectRange;
            if (TargetRules.AddSummon(caster, player, radius, false) is { } ownSummon)
            {
                targets.Add(ownSummon);
            }

            foreach (var member in OnlineClanMates(player))
            {
                if (!TargetRules.CheckPvpSkill(player, member, skill))
                {
                    continue;
                }

                if (TargetRules.AddSummon(caster, member, radius, false) is { } memberSummon)
                {
                    targets.Add(memberSummon);
                }

                if (TargetRules.AddCharacter(caster, member, radius, false))
                {
                    targets.Add(member);
                }
            }
        }
        else if (caster is Npc npc)
        {
            targets.Add(npc);
            if (npc.Clans.Count == 0)
            {
                return targets;
            }

            foreach (var other in WorldRegistry.GetVisibleObjectsInRange<Npc>(npc, skill.CastRange))
            {
                if (!npc.IsInMyClan(other))
                {
                    continue;
                }

                var maxTargets = skill.RollAffectLimit();
                if (maxTargets > 0 && targets.Count >= maxTargets)
                {
                    break;
                }

                targets.Add(other);
            }
        }

        return targets;
    }

    /// <summary>The online players of the player's clan, other than the player. A player with no clan has none.</summary>
    internal static IEnumerable<Player> OnlineClanMates(Player player) =>
        player.ClanId == 0 ? [] : player.Registry.Players.Where(member => member != player && member.ClanId == player.ClanId);
}

/// <summary>
/// The first monster of the caster's clans within its cast range, or the caster itself when there is none. A caster that is not a monster reaches
/// nothing.
/// </summary>
internal sealed class ClanMemberTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.ClanMember;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        if (request.Caster is not Npc npc)
        {
            return [];
        }

        if (npc.Clans.Count == 0)
        {
            return [npc];
        }

        foreach (var other in WorldRegistry.GetVisibleObjectsInRange<Npc>(npc, request.Skill.CastRange))
        {
            if (npc.IsInMyClan(other))
            {
                return [other];
            }
        }

        return [npc];
    }
}

/// <summary>
/// The dead players of the caster's clan within its affect range, or the dead monsters of its clans in the cast range of a monster. The clan mates are
/// taken from the players that are online, as the reference takes them from its clan members.
/// </summary>
internal sealed class CorpseClanTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.CorpseClan;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, onlyFirst, _, _) = request;
        var targets = new List<WorldObject>();
        if (caster.IsPlayable)
        {
            var player = TargetRules.PlayerOf(caster);
            if (player is null || player.ClanId == 0)
            {
                return targets;
            }

            var radius = skill.AffectRange;
            var maxTargets = skill.RollAffectLimit();
            foreach (var member in ClanTarget.OnlineClanMates(player))
            {
                if (!TargetRules.CheckPvpSkill(player, member, skill) || !TargetRules.AddCharacter(caster, member, radius, true))
                {
                    continue;
                }

                targets.Add(member);
                if (onlyFirst)
                {
                    return targets;
                }

                if (maxTargets > 0 && targets.Count >= maxTargets)
                {
                    break;
                }
            }
        }
        else if (caster is Npc npc)
        {
            targets.Add(npc);
            if (npc.Clans.Count == 0)
            {
                return targets;
            }

            foreach (var other in WorldRegistry.GetVisibleObjectsInRange<Npc>(npc, skill.CastRange))
            {
                if (!npc.IsInMyClan(other))
                {
                    continue;
                }

                if (targets.Count >= skill.RollAffectLimit())
                {
                    break;
                }

                targets.Add(other);
            }
        }

        return targets;
    }
}
