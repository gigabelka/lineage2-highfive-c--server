#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/{Action,RequestTargetCanceld}.java (the checks of a click and of a request
// to drop the target) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.World;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Clients;

/// <summary>
/// The client's clicks on objects and its requests to drop the target. The player-action flood protector guards a click, and a click it refuses is not
/// answered, as the reference does.
/// </summary>
public sealed partial class GameClient
{
    /// <summary>The line the reference sends when the target is held by an effect and cannot be dropped.</summary>
    private const string LockedTargetMessage = "Failed to disable attack target.";

    /// <summary>
    /// The client clicks an object. The object is the character's target, or an object that the character sees in its own instance, or the character
    /// itself; anything else is refused. Every click is answered with an <c>ActionFailed</c> at its end, as the reference's click handlers do, so the
    /// client leaves its waiting state.
    /// </summary>
    /// <param name="objectId">The object clicked.</param>
    /// <param name="actionId">Zero for a simple click, one for a shift click.</param>
    internal void ClickObject(int objectId, int actionId)
    {
        var player = Player;
        if (player is null || !_flood.CanPerformPlayerAction())
        {
            return;
        }

        var obj = player.Target is { } target && target.ObjectId == objectId ? target : player.Registry.FindObject(objectId);
        if (obj is null || !CanBeClicked(player, obj))
        {
            WritePacket(new ActionFailedPacket());
            return;
        }

        if (actionId is 0 or 1)
        {
            player.Click(obj, shift: actionId == 1);
        }
        else
        {
            _logger.LogWarning("The character {ObjectId} sent the click kind {ActionId}, which the reference refuses.", player.ObjectId, actionId);
        }

        WritePacket(new ActionFailedPacket());
    }

    /// <summary>
    /// The client asks to drop its target. A target held by an effect stays, and the client is told so. A plain request (zero) first stops a cast that
    /// can still be stopped; any other request drops the target.
    /// </summary>
    /// <param name="unselect">Zero for a plain request, as the client sends it; any other value drops the target only.</param>
    internal void CancelTarget(short unselect)
    {
        var player = Player;
        if (player is null)
        {
            return;
        }

        if (player.LockedTarget is not null)
        {
            player.Notifier?.SendMessage(LockedTargetMessage);
            return;
        }

        if (unselect == 0 && player.IsCastingNow && player.CanAbortCast)
        {
            player.AbortCast();
            return;
        }

        if (player.Target is not null)
        {
            player.SelectTarget(null);
        }
    }

    /// <summary>Whether the character may click the object: it is the character itself, or an object the character sees in the same instance.</summary>
    internal static bool CanBeClicked(Player player, WorldObject obj) =>
        ReferenceEquals(obj, player) || (obj.InstanceId == player.InstanceId && WorldVisibility.VisibleFrom(player).Contains(obj));
}
