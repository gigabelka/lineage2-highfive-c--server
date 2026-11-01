#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/handler/{IAdminCommandHandler,IUserCommandHandler,IVoicedCommandHandler,IBypassHandler,
// IChatHandler,IItemHandler,IActionClickHandler,IActionShiftHandler,IPunishmentHandler,ICommunityBoardHandler}.java (the shape of each handler and the keys its
// registry looks it up by) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Items;
using L2.GameServer.World;

namespace L2.GameServer.Handlers;

/// <summary>An administrative command, such as <c>admin_spawn</c>. The command names carry the reference's <c>admin_</c> prefix.</summary>
public interface IAdminCommandHandler : IHandler<string>
{
    /// <summary>Runs the command with its arguments, as the client sent them.</summary>
    /// <returns>Whether the command ran. A refused command has told the character why through its notifier.</returns>
    bool OnCommand(string command, Player player);
}

/// <summary>A voiced command, such as the reference's <c>.menu</c>. The name is written without its leading dot.</summary>
public interface IVoicedCommandHandler : IHandler<string>
{
    /// <summary>Runs the command; <paramref name="parameters"/> is everything after the command and a space, or an empty string.</summary>
    bool OnCommand(string command, Player player, string parameters);
}

/// <summary>A user command, such as <c>/sit</c>, keyed by its protocol id.</summary>
public interface IUserCommandHandler : IHandler<int>
{
    bool OnCommand(int id, Player player);
}

/// <summary>A server bypass, which is what a link of an HTML page sends. The origin is the NPC the page belongs to, when there is one.</summary>
public interface IBypassHandler : IHandler<string>
{
    bool OnCommand(string command, Player player, Creature? origin);
}

/// <summary>A chat channel. A handler serves one or more <see cref="ChatType"/> values.</summary>
public interface IChatHandler : IHandler<ChatType>
{
    void OnChat(ChatType type, Player player, string? target, string text);
}

/// <summary>What an item does when it is used, keyed by the item's handler name from the datapack.</summary>
public interface IItemHandler : IHandler<string>
{
    bool OnItemUse(Player player, ItemInstance item, bool forceUse);
}

/// <summary>What a click on an object does, keyed by the C# type of the object.</summary>
public interface IActionClickHandler : IHandler<Type>
{
    bool OnAction(Player player, WorldObject target, bool interact);
}

/// <summary>What a shift-click on an object does, keyed by the C# type of the object.</summary>
public interface IActionShiftHandler : IHandler<Type>
{
    bool OnAction(Player player, WorldObject target, bool interact);
}

/// <summary>
/// A punishment. The reference keys its handlers by the punishment type and gives each an <c>onStart</c> and an <c>onEnd</c> with the task; the port has no
/// punishment task yet, so the handler is told the character and the name of the punishment instead.
/// </summary>
public interface IPunishmentHandler : IHandler<string>
{
    void OnStart(Player player, string punishment);

    void OnEnd(Player player, string punishment);
}

/// <summary>A community board command, such as <c>_bbshome</c>.</summary>
public interface ICommunityBoardHandler : IHandler<string>
{
    bool OnCommand(string command, Player player);
}
