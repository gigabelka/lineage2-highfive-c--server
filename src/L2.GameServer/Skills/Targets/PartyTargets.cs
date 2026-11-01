#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/targets/Party.java, PartyMember.java, PartyNotMe.java, PartyOther.java, TargetParty.java, PartyClan.java and CommandChannel.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.World;

namespace L2.GameServer.Skills.Targets;

/// <summary>
/// The caster with its summon, and the members of its party with their summons, each in the affect range of the caster. A summon's party is its
/// owner's, so a summon casts for its party as its owner does.
/// </summary>
internal sealed class PartyTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.Party;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var caster = request.Caster;
        var targets = new List<WorldObject> { caster };
        if (request.OnlyFirst)
        {
            return targets;
        }

        var radius = request.Skill.AffectRange;
        var player = TargetRules.PlayerOf(caster);
        if (player is null)
        {
            return targets;
        }

        if (caster is Summon)
        {
            if (TargetRules.AddCharacter(caster, player, radius, false))
            {
                targets.Add(player);
            }
        }
        else if (caster is Player && TargetRules.AddSummon(caster, player, radius, false) is { } ownSummon)
        {
            targets.Add(ownSummon);
        }

        var party = player.Party;
        if (party is null)
        {
            return targets;
        }

        foreach (var member in party.Members)
        {
            if (member == player)
            {
                continue;
            }

            if (TargetRules.AddCharacter(caster, member, radius, false))
            {
                targets.Add(member);
            }

            if (TargetRules.AddSummon(caster, member, radius, false) is { } memberSummon)
            {
                targets.Add(memberSummon);
            }
        }

        return targets;
    }
}

/// <summary>
/// A party member that is alive: the caster itself, a party partner of the caster, or the summon and the owner of the caster. The reference reports a
/// wrong target to a player that names another player; the port reports nothing, since it has no messages to send yet.
/// </summary>
internal sealed class PartyMemberTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.PartyMember;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (_, caster, _, target, _) = request;
        if (target is null || target.IsDead)
        {
            return [];
        }

        if (target == caster || TargetRules.IsInPartyWith(caster, target))
        {
            return [target];
        }

        if (caster is Player player && target is Summon summon && player.Summon == summon)
        {
            return [target];
        }

        if (caster is Summon ownSummon && target is Player owner && owner.Summon == ownSummon)
        {
            return [target];
        }

        return [];
    }
}

/// <summary>
/// The party members of the caster, other than the caster, that are alive and within the party range and the affect range of the caster, each with its
/// summon when that is alive. The party range is <c>AltPartyRange</c> of the player settings.
/// </summary>
internal sealed class PartyNotMeTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.PartyNotme;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var caster = request.Caster;
        var targets = new List<WorldObject>();
        var party = TargetRules.PartyOf(caster);
        if (party is null)
        {
            return targets;
        }

        var partyRange = caster.Registry.Parties.AltPartyRange;
        var skillRange = request.Skill.AffectRange;
        foreach (var member in party.Members)
        {
            if (member.IsDead || member == caster || !WorldRange.IsInRange(partyRange, caster, member))
            {
                continue;
            }

            if (skillRange > 0 && !WorldRange.IsInRange(skillRange, caster, member))
            {
                continue;
            }

            targets.Add(member);
            if (member.Summon is { IsDead: false } summon)
            {
                targets.Add(summon);
            }
        }

        return targets;
    }
}

/// <summary>
/// A living party member of the target, other than the caster, when the target is in the caster's party. The two force buffs of the reference reach only
/// the fighters, or only the mages, of the party.
/// </summary>
internal sealed class PartyOtherTarget : ITargetTypeHandler
{
    /// <summary>The force buff that reaches the members who are not mages.</summary>
    private const int FightersForceBuff = 426;

    /// <summary>The force buff that reaches the mages of the party.</summary>
    private const int MagesForceBuff = 427;

    public TargetType TargetType => TargetType.PartyOther;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, _, target, _) = request;
        if (target is null || target == caster || !TargetRules.IsInPartyWith(caster, target) || target.IsDead)
        {
            return [];
        }

        if (target is Player player)
        {
            if (skill.Id == FightersForceBuff && player.IsMageClass)
            {
                return [];
            }

            if (skill.Id == MagesForceBuff && !player.IsMageClass)
            {
                return [];
            }
        }

        return [target];
    }
}

/// <summary>
/// The targeted player's party, with the summons of its members, each in the affect range of the target. A target with no party is the only one. The
/// reference reads the player from the creature's own target, which the port takes as the target argument; a target that is not a player reaches nothing,
/// as the reference's null player does.
/// </summary>
internal sealed class TargetPartyTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.TargetParty;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, _, target, _) = request;
        var targets = new List<WorldObject>();
        if (target is null || target.IsDead || target == caster)
        {
            return targets;
        }

        var player = TargetRules.PlayerOf(target);
        if (player is null)
        {
            return targets;
        }

        var party = player.Party;
        if (party is null)
        {
            targets.Add(target);
            return targets;
        }

        var radius = skill.AffectRange;
        foreach (var member in party.Members)
        {
            if (TargetRules.AddCharacter(player, member, radius, false))
            {
                targets.Add(member);
            }

            if (TargetRules.AddSummon(player, member, radius, false) is { } memberSummon)
            {
                targets.Add(memberSummon);
            }
        }

        return targets;
    }
}

/// <summary>
/// The caster and the players around it that share its clan or its party, each with its summon, up to the affect limit. The reference restricts it in an
/// Olympiad and in a duel; neither is ported.
/// </summary>
internal sealed class PartyClanTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.PartyClan;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, onlyFirst, _, _) = request;
        var player = TargetRules.PlayerOf(caster);
        if (player is null)
        {
            return [];
        }

        var targets = new List<WorldObject> { player };
        if (onlyFirst)
        {
            return targets;
        }

        var radius = skill.AffectRange;
        var hasClan = player.ClanId != 0;
        var hasParty = player.Party is not null;
        if (TargetRules.AddSummon(caster, player, radius, false) is { } ownSummon)
        {
            targets.Add(ownSummon);
        }

        if (!hasClan && !hasParty)
        {
            return targets;
        }

        var maxTargets = skill.RollAffectLimit();
        foreach (var obj in WorldRegistry.GetVisibleObjectsInRange<Player>(caster, radius))
        {
            var sameClan = hasClan && obj.ClanId == player.ClanId;
            var sameParty = hasParty && TargetRules.IsInPartyWith(player, obj);
            if (!sameClan && !sameParty)
            {
                continue;
            }

            if (!TargetRules.CheckPvpSkill(player, obj, skill))
            {
                continue;
            }

            if (TargetRules.AddSummon(caster, obj, radius, false) is { } summon)
            {
                targets.Add(summon);
            }

            if (!TargetRules.AddCharacter(caster, obj, radius, false))
            {
                continue;
            }

            targets.Add(obj);
            if (maxTargets > 0 && targets.Count >= maxTargets)
            {
                break;
            }
        }

        return targets;
    }
}

/// <summary>
/// The party of the caster, within the affect range of the caster, up to the affect limit. The reference takes the command channel of the party first; the
/// port has no command channel, so the party is the whole of it.
/// </summary>
internal sealed class CommandChannelTarget : ITargetTypeHandler
{
    public TargetType TargetType => TargetType.CommandChannel;

    public IReadOnlyList<WorldObject> GetTargetList(SkillTargetRequest request)
    {
        var (skill, caster, _, _, _) = request;
        var player = TargetRules.PlayerOf(caster);
        if (player is null)
        {
            return [];
        }

        var targets = new List<WorldObject> { player };
        var radius = skill.AffectRange;
        if (TargetRules.AddSummon(caster, player, radius, false) is { } ownSummon)
        {
            targets.Add(ownSummon);
        }

        var party = player.Party;
        if (party is null)
        {
            return targets;
        }

        var maxTargets = skill.RollAffectLimit();
        foreach (var member in party.Members)
        {
            if (caster == member || !TargetRules.AddCharacter(caster, member, radius, false))
            {
                continue;
            }

            targets.Add(member);
            if (targets.Count >= maxTargets)
            {
                break;
            }
        }

        return targets;
    }
}
