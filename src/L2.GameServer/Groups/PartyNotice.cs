#nullable enable

using L2.GameServer.Actors;

namespace L2.GameServer.Groups;

/// <summary>What happened in a party. The party reports each one to its listener, and the client layer turns it into a message or a packet.</summary>
public enum PartyNoticeKind
{
    /// <summary>A player joined. The subject is the player.</summary>
    MemberJoined,

    /// <summary>A member left. The subject is the member.</summary>
    MemberLeft,

    /// <summary>The leader expelled a member. The subject is the member.</summary>
    MemberExpelled,

    /// <summary>A member's connection closed. The subject is the member.</summary>
    MemberDisconnected,

    /// <summary>The leader changed. The subject is the new leader.</summary>
    LeaderChanged,

    /// <summary>The party disperses. It is reported before any member leaves.</summary>
    Disbanded,

    /// <summary>The leader asked for a loot rule. The subject is the leader; the distribution is the rule asked for.</summary>
    LootChangeRequested,

    /// <summary>The loot rule did not change: a member refused, or the answers did not come in time.</summary>
    LootChangeCancelled,

    /// <summary>The loot rule changed. The distribution is the new rule.</summary>
    LootChanged,
}

/// <summary>One notice of a party.</summary>
/// <param name="Kind">What happened.</param>
/// <param name="Subject">The player the notice is about, when it is about one.</param>
/// <param name="Distribution">The loot rule, for the notices about the loot rule.</param>
public readonly record struct PartyNotice(PartyNoticeKind Kind, Player? Subject = null, PartyDistributionType? Distribution = null);
