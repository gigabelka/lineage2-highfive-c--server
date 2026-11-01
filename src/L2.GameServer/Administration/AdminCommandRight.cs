#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/holders/AccessRight.java (the command, its description, the level it needs and whether it
// asks for a confirmation) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Administration;

/// <summary>
/// One row of <c>config/AdminCommands.xml</c>: an administrative command, the access level it needs, its description and whether the client asks for a
/// confirmation before the command runs.
/// </summary>
/// <param name="Command">The command with the reference's <c>admin_</c> prefix, such as <c>admin_spawn</c>.</param>
/// <param name="Description">The text the command list shows.</param>
/// <param name="AccessLevel">The level the command needs; a level inherits it through its child chain.</param>
/// <param name="RequireConfirm">Whether the client shows a confirmation dialog before the command runs.</param>
public sealed record AdminCommandRight(string Command, string Description, int AccessLevel, bool RequireConfirm);
