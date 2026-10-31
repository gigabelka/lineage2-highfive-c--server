#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/ValidatePosition.java (the decisions on the reported position) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.World;

namespace L2.GameServer.Movement;

/// <summary>What the server does with a position that the client reports while it moves.</summary>
/// <param name="Dropped">The report is ignored. The client sent an empty position while the character is elsewhere.</param>
/// <param name="RestoreLastServerPosition">The reported height is outside the valid range; the character goes back to its last place.</param>
/// <param name="SendCorrection">The server sends its own position to the client, so that the client snaps back.</param>
/// <param name="NewPosition">The position the server moves the character to, or null when it stays where it is.</param>
public readonly record struct PositionCheck(bool Dropped, bool RestoreLastServerPosition, bool SendCorrection, Location? NewPosition);

/// <summary>
/// Decides how the server treats a position from the client. The checks follow the reference's packet handler: the client may be
/// a little ahead of the server, and a larger gap is corrected or accepted depending on its size. The reference's branches for
/// flying, water, vehicles, blink and doors are not ported; they need the states that come with M5 and later, or geodata.
/// </summary>
public static class ClientPositionCheck
{
    /// <summary>A horizontal gap of 600 units or more is not compared at all: the reference says it would disturb the view of others.</summary>
    private const int MaxSquaredGap = 360000;

    /// <summary>A horizontal gap of 500 units or more is corrected.</summary>
    private const int CorrectionSquaredGap = 250000;

    /// <summary>A height gap above 200 units is looked at, and a gap below 1500 units is followed rather than corrected.</summary>
    private const int HeightChange = 200;
    private const int MaxFollowedHeightChange = 1500;

    /// <summary>The client's height may change by less than this from its last report for the server to follow it.</summary>
    private const int MaxClientHeightStep = 800;

    /// <summary>Heights beyond this range are not real; the reference treats them as corrupt.</summary>
    private const int MaxHeight = 20000;

    /// <param name="server">The position the server has.</param>
    /// <param name="clientX">The client's x.</param>
    /// <param name="clientY">The client's y.</param>
    /// <param name="clientZ">The client's z.</param>
    /// <param name="lastClientZ">The z the client reported last time.</param>
    /// <param name="moveSpeed">The move speed of the character; a gap larger than one tick of movement is out of sync.</param>
    public static PositionCheck Check(Location server, int clientX, int clientY, int clientZ, int lastClientZ, double moveSpeed)
    {
        if (clientX == 0 && clientY == 0 && server.X != 0)
        {
            return new PositionCheck(Dropped: true, RestoreLastServerPosition: false, SendCorrection: false, NewPosition: null);
        }

        if (clientZ < -MaxHeight || clientZ > MaxHeight)
        {
            return new PositionCheck(Dropped: false, RestoreLastServerPosition: true, SendCorrection: false, NewPosition: null);
        }

        var realX = server.X;
        var realY = server.Y;
        var realZ = server.Z;
        var dx = clientX - realX;
        var dy = clientY - realY;
        var dz = clientZ - realZ;
        var squaredGap = ((double)dx * dx) + ((double)dy * dy);
        var sendCorrection = false;
        var moved = false;

        if (squaredGap < MaxSquaredGap && (squaredGap > CorrectionSquaredGap || Math.Abs(dz) > HeightChange))
        {
            if (Math.Abs(dz) > HeightChange && Math.Abs(dz) < MaxFollowedHeightChange && Math.Abs(clientZ - lastClientZ) < MaxClientHeightStep)
            {
                // A stair or a slope: the server follows the client's height.
                realZ = clientZ;
                moved = true;
            }
            else
            {
                sendCorrection = true;
            }
        }

        // The gap that matters for the out-of-sync check is the one from where the character is now, after the step above.
        var syncX = clientX - realX;
        var syncY = clientY - realY;
        var syncZ = clientZ - realZ;
        if (Math.Sqrt(((double)syncX * syncX) + ((double)syncY * syncY) + ((double)syncZ * syncZ)) > moveSpeed)
        {
            // Without geodata the height the server would find is the one it has, so the higher of the two is kept.
            var z = realZ > clientZ ? realZ : clientZ;
            return new PositionCheck(Dropped: false, RestoreLastServerPosition: false, sendCorrection, new Location(clientX, clientY, z, server.Heading));
        }

        var newPosition = moved ? new Location(realX, realY, realZ, server.Heading) : (Location?)null;
        return new PositionCheck(Dropped: false, RestoreLastServerPosition: false, sendCorrection, newPosition);
    }
}
