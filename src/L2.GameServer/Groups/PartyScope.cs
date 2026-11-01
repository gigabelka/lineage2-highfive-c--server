#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/ai/others/NpcBuffers/NpcBufferAI.java (the case of the scope PARTY, which is the only code that reads it) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.World;

namespace L2.GameServer.Groups;

/// <summary>
/// The players that a skill with the affect scope <c>PARTY</c> reaches: the living members of the caster's party in range of the origin, or the
/// caster alone when it has no party and it is alive and in range. The reference reads this scope only in its NPC buffers, whose skills are cast
/// from an NPC. The scope <c>PARTY_PLEDGE</c> is declared by the reference and read nowhere, so it has no code here.
/// </summary>
public static class PartyScope
{
    /// <summary>The players the scope reaches, in party order.</summary>
    /// <param name="caster">The player the skill is cast for.</param>
    /// <param name="origin">The object the range is measured from: the caster, or the NPC that casts for it.</param>
    /// <param name="range">The affect range of the skill.</param>
    public static IReadOnlyList<Player> Targets(Player caster, WorldObject origin, int range)
    {
        var party = caster.Party;
        if (party is null)
        {
            var alone = new List<Player>();
            if (!caster.IsDead && WorldRange.IsInRange(range, origin, caster))
            {
                alone.Add(caster);
            }

            return alone;
        }

        return party.Members
            .Where(member => !member.IsDead && WorldRange.IsInRange(range, origin, member))
            .ToList();
    }
}
