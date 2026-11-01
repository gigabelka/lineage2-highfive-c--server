#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/type/NoRestartZone.java (the no-restart flag of a character, and the times of the login check, which is not ported) and ConditionZone.java (the no-bookmark and no-item-drop flags of a character) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using L2.GameServer.Actors;

namespace L2.GameServer.Zones;

/// <summary>
/// A zone in which a character may not return to the selection of characters. Its characters hold the no-restart flag. The reference's check of a
/// character who logs in after a long absence is not ported, because the login does not reach the zone. The reference ignores an <c>instanceId</c> here,
/// so the zone applies in the shared world and in any instance, as the datapack writes it, and the port does the same.
/// </summary>
public sealed class NoRestartZone(int id, ZoneForm form) : ZoneType(id, form)
{
    /// <summary>The time, in milliseconds, after which a character that has been away is sent to the town at its login, from <c>restartTime</c>.</summary>
    public int RestartTimeMilliseconds { get; private set; }

    /// <summary>The time, in milliseconds, from the start of the server before that check applies, from <c>restartAllowedTime</c>.</summary>
    public int RestartAllowedTimeMilliseconds { get; private set; }

    public override bool SetParameter(string name, string value)
    {
        switch (name)
        {
            case "restartAllowedTime":
                RestartAllowedTimeMilliseconds = int.Parse(value, CultureInfo.InvariantCulture) * 1000;
                return true;
            case "restartTime":
                RestartTimeMilliseconds = int.Parse(value, CultureInfo.InvariantCulture) * 1000;
                return true;
            case "instanceId":
                return true;
            default:
                return base.SetParameter(name, value);
        }
    }

    protected override void OnEnter(Creature creature)
    {
        if (creature is Player)
        {
            creature.SetInsideZone(ZoneId.NoRestart, true);
        }
    }

    protected override void OnExit(Creature creature)
    {
        if (creature is Player)
        {
            creature.SetInsideZone(ZoneId.NoRestart, false);
        }
    }
}

/// <summary>
/// A zone that forbids a character to bookmark its place, or to drop an item, as its <c>NoBookmark</c> and <c>NoItemDrop</c> parameters say. Its characters
/// hold the matching flags; the bookmark and the drop are not ported, so the flags are read by no code yet.
/// </summary>
public sealed class ConditionZone(int id, ZoneForm form) : ZoneType(id, form)
{
    private bool _noBookmark;
    private bool _noItemDrop;

    public override bool SetParameter(string name, string value)
    {
        switch (name)
        {
            case "NoBookmark":
                _noBookmark = bool.Parse(value);
                return true;
            case "NoItemDrop":
                _noItemDrop = bool.Parse(value);
                return true;
            default:
                return base.SetParameter(name, value);
        }
    }

    protected override void OnEnter(Creature creature)
    {
        if (creature is not Player)
        {
            return;
        }

        if (_noBookmark)
        {
            creature.SetInsideZone(ZoneId.NoBookmark, true);
        }

        if (_noItemDrop)
        {
            creature.SetInsideZone(ZoneId.NoItemDrop, true);
        }
    }

    protected override void OnExit(Creature creature)
    {
        if (creature is not Player)
        {
            return;
        }

        if (_noBookmark)
        {
            creature.SetInsideZone(ZoneId.NoBookmark, false);
        }

        if (_noItemDrop)
        {
            creature.SetInsideZone(ZoneId.NoItemDrop, false);
        }
    }
}
