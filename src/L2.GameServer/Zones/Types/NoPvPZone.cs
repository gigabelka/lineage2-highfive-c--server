#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/type/NoPvPZone.java (the no-PvP flag, which the peace mode can turn off) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;

namespace L2.GameServer.Zones;

/// <summary>
/// A zone in which no creature may attack a player, unless the peace mode of <c>General.ini</c> is 2. The reference's refresh of the players inside when
/// the zone is enabled again is not ported: an enabled zone takes its creatures at their next move.
/// </summary>
public sealed class NoPvPZone(int id, ZoneForm form, ZoneSettings settings) : ZoneType(id, form)
{
    protected override void OnEnter(Creature creature)
    {
        if (settings.PeaceZoneMode != ZoneSettings.NoPeaceFlags)
        {
            creature.SetInsideZone(ZoneId.NoPvp, true);
        }
    }

    protected override void OnExit(Creature creature)
    {
        if (settings.PeaceZoneMode != ZoneSettings.NoPeaceFlags)
        {
            creature.SetInsideZone(ZoneId.NoPvp, false);
        }
    }
}
