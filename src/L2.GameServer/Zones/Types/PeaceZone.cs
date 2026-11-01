#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/type/PeaceZone.java (the peace flag, and the no-store flag of a zone that forbids a shop; the siege exception of the peace mode has no siege to apply to) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;

namespace L2.GameServer.Zones;

/// <summary>
/// A zone in which no player fights another. Its creatures hold the peace flag, unless the peace mode of <c>General.ini</c> is 2, and the no-store flag when
/// the zone forbids a shop.
/// </summary>
public sealed class PeaceZone(int id, ZoneForm form, ZoneSettings settings) : ZoneType(id, form)
{
    protected override void OnEnter(Creature creature)
    {
        if (settings.PeaceZoneMode != ZoneSettings.NoPeaceFlags)
        {
            creature.SetInsideZone(ZoneId.Peace, true);
        }

        if (!AllowStore)
        {
            creature.SetInsideZone(ZoneId.NoStore, true);
        }
    }

    protected override void OnExit(Creature creature)
    {
        if (settings.PeaceZoneMode != ZoneSettings.NoPeaceFlags)
        {
            creature.SetInsideZone(ZoneId.Peace, false);
        }

        if (!AllowStore)
        {
            creature.SetInsideZone(ZoneId.NoStore, false);
        }
    }
}
