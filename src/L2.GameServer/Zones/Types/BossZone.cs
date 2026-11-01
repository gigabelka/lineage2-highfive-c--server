#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/type/BossZone.java (the admission of a character to a boss's lair, and the teleport out of one who is not admitted, to the point the zone names or to the town) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using L2.GameServer.Actors;
using L2.GameServer.World;

namespace L2.GameServer.Zones;

/// <summary>
/// The lair of a boss. A character who enters it is teleported out, unless it has been admitted: a boss's AI admits the characters it lets in, and a
/// character who left the lair while logged in may come back within its re-entry time. The port has no code that admits anyone yet and writes no logout
/// records, so every entry is refused until the grand boss AI and the logout records are ported. A summon is not refused here: summons are not ported.
/// </summary>
public sealed class BossZone(int id, ZoneForm form, Location townPoint) : ZoneType(id, form)
{
    private readonly HashSet<int> _playersAllowed = [];
    private readonly Dictionary<int, long> _reEntryTimes = [];
    private int _oustX;
    private int _oustY;
    private int _oustZ;

    /// <summary>The time, in milliseconds, after a logout in which the character may come back, from <c>InvadeTime</c>.</summary>
    public int InvadeTimeMilliseconds { get; private set; }

    /// <summary>The characters the boss has admitted, by object id.</summary>
    public IReadOnlySet<int> PlayersAllowed => _playersAllowed;

    /// <summary>The time, in Unix milliseconds, until which a character who logged out inside the lair may come back, by object id.</summary>
    public IReadOnlyDictionary<int, long> ReEntryTimes => _reEntryTimes;

    /// <summary>Admits a character, so that it is not refused at its next entry.</summary>
    public void AllowPlayer(int objectId) => _playersAllowed.Add(objectId);

    public override bool SetParameter(string name, string value)
    {
        switch (name)
        {
            case "InvadeTime":
                InvadeTimeMilliseconds = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            case "oustX":
                _oustX = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            case "oustY":
                _oustY = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            case "oustZ":
                _oustZ = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            default:
                return base.SetParameter(name, value);
        }
    }

    protected override void OnEnter(Creature creature)
    {
        if (creature is not Player player || IsAdmitted(player.ObjectId, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()))
        {
            return;
        }

        if (_oustX != 0 && _oustY != 0 && _oustZ != 0)
        {
            player.Registry.Teleport(player, _oustX, _oustY, _oustZ, WorldRegistry.UniverseInstanceId);
        }
        else
        {
            player.Registry.Teleport(player, townPoint.X, townPoint.Y, townPoint.Z, WorldRegistry.UniverseInstanceId);
        }
    }

    /// <summary>
    /// The reference's admission. A character with a re-entry time that has not passed is admitted, and the time is used up. A character admitted without one
    /// is admitted only in the window after the server's start, which the port does not model, so it is removed from the list and refused.
    /// </summary>
    private bool IsAdmitted(int objectId, long nowMilliseconds)
    {
        if (!_playersAllowed.Contains(objectId))
        {
            return false;
        }

        if (_reEntryTimes.Remove(objectId, out var expiration))
        {
            if (expiration > nowMilliseconds)
            {
                return true;
            }
        }

        _playersAllowed.Remove(objectId);
        return false;
    }
}
