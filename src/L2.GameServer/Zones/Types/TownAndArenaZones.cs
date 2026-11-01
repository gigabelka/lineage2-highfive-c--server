#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/type/TownZone.java (the town flag, and the town and tax identifiers) and ArenaZone.java (the PvP flag of a combat zone) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using L2.GameServer.Actors;

namespace L2.GameServer.Zones;

/// <summary>
/// A town. Its creatures hold the town flag. The town and the tax identifiers are read and kept; the castle tax is not ported, because no castle is.
/// </summary>
public sealed class TownZone(int id, ZoneForm form) : ZoneType(id, form)
{
    /// <summary>The town the zone belongs to, from <c>townId</c>, or 0.</summary>
    public int TownId { get; private set; }

    /// <summary>The castle whose tax the zone takes, from <c>taxById</c>, or 0.</summary>
    public int TaxById { get; private set; }

    public override bool SetParameter(string name, string value)
    {
        switch (name)
        {
            case "townId":
                TownId = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            case "taxById":
                TaxById = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            default:
                return base.SetParameter(name, value);
        }
    }

    protected override void OnEnter(Creature creature) => creature.SetInsideZone(ZoneId.Town, true);

    protected override void OnExit(Creature creature) => creature.SetInsideZone(ZoneId.Town, false);
}

/// <summary>
/// A combat zone. Its creatures hold the PvP flag. The reference's system message on entering and leaving it is a packet, which comes with the client
/// layer.
/// </summary>
public sealed class ArenaZone(int id, ZoneForm form) : ZoneType(id, form)
{
    protected override void OnEnter(Creature creature) => creature.SetInsideZone(ZoneId.Pvp, true);

    protected override void OnExit(Creature creature) => creature.SetInsideZone(ZoneId.Pvp, false);
}
