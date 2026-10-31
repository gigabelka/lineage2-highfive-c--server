// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/network/serverpackets/ServerList.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.LoginServer.GameServers;

namespace L2.LoginServer.Login;

/// <summary>One server as the client sees it: the entry and whether the client may see it as up.</summary>
public sealed record ServerListItem(ServerEntry Entry, bool Up);

/// <summary>The characters of one account on one server.</summary>
public sealed record CharacterCount(int ServerId, CharacterSummary Summary);

/// <summary>Everything the server list packet needs.</summary>
/// <param name="Servers">The servers that the client may see.</param>
/// <param name="LastServer">The server the account last played on.</param>
/// <param name="Characters">The characters the account has, per server.</param>
/// <param name="NowMilliseconds">The time the list was built, to turn the deletion times into seconds left.</param>
public sealed record ServerListData(
    IReadOnlyList<ServerListItem> Servers,
    int LastServer,
    IReadOnlyList<CharacterCount> Characters,
    long NowMilliseconds);
