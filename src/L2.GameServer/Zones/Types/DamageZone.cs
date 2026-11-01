#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/type/DamageZone.java (the HP and MP lost per second by a character inside, with its vulnerability to the zone) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using L2.GameServer.Actors;
using L2.GameServer.Stats;

namespace L2.GameServer.Zones;

/// <summary>
/// A zone that drains the HP and the MP of the characters inside it, per second. It acts on playable creatures by default, and damages characters only. A
/// zone that belongs to a castle is active only during a siege, and the port runs no siege, so such a zone never damages anyone: that is the reference's
/// behaviour when a castle has no siege in progress.
/// </summary>
public sealed class DamageZone : ZoneType
{
    private readonly ZoneTimer _timer = new(initialDelayMilliseconds: 10, reuseMilliseconds: 5000);

    public DamageZone(int id, ZoneForm form)
        : base(id, form)
    {
        SetTarget(ZoneTarget.Playable);
    }

    /// <summary>The HP a character loses per second in the zone, from <c>dmgHPSec</c>.</summary>
    public int HpPerSecond { get; private set; } = 200;

    /// <summary>The MP a character loses per second in the zone, from <c>dmgMPSec</c>.</summary>
    public int MpPerSecond { get; private set; }

    /// <summary>The castle the zone belongs to, from <c>castleId</c>, or 0 for none.</summary>
    public int CastleId { get; private set; }

    public override bool SetParameter(string name, string value)
    {
        switch (name)
        {
            case "dmgHPSec":
                HpPerSecond = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            case "dmgMPSec":
                MpPerSecond = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            case "castleId":
                CastleId = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            case "initialDelay":
                _timer.InitialDelayMilliseconds = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            case "reuse":
                _timer.ReuseMilliseconds = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            default:
                return base.SetParameter(name, value);
        }
    }

    protected override void OnEnter(Creature creature)
    {
        if (CastleId > 0 || (HpPerSecond == 0 && MpPerSecond == 0))
        {
            return;
        }

        if (_timer.Start(creature.Registry.Clock.GameTicks))
        {
            creature.Registry.ZoneTasks.Activate(this);
        }
    }

    internal override bool RunTimer(int tick)
    {
        if (CharactersInside.Count == 0)
        {
            _timer.Stop();
            return false;
        }

        if (!Enabled || !_timer.TakeDue(tick))
        {
            return true;
        }

        foreach (var creature in CharactersInside)
        {
            if (creature is not Player || creature.IsDead)
            {
                continue;
            }

            var multiplier = 1 + (creature.CalcStat(Stat.DamageZoneVuln, 0, null, null) / 100);
            if (HpPerSecond != 0)
            {
                creature.ReduceCurrentHp(HpPerSecond * multiplier, creature, null);
            }

            if (MpPerSecond != 0)
            {
                creature.ReduceCurrentMp(MpPerSecond * multiplier);
            }
        }

        return true;
    }
}
