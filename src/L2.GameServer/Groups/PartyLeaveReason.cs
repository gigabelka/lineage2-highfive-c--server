#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/groups/PartyMessageType.java (the reason a member leaves, which chooses the message it gets) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

namespace L2.GameServer.Groups;

/// <summary>Why a member leaves a party. The reference calls it the message type, because the reason chooses the message.</summary>
public enum PartyLeaveReason
{
    /// <summary>The leader expelled the member.</summary>
    Expelled,

    /// <summary>The member left on its own.</summary>
    Left,

    /// <summary>The party disperses, so the member leaves with no message of its own.</summary>
    None,

    /// <summary>The member's connection closed. A disconnected leader is replaced even when the leader rule is off.</summary>
    Disconnected,
}
