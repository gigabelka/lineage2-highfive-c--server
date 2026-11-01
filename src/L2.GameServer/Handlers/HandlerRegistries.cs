#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/handler/{AdminCommandHandler,VoicedCommandHandler,UserCommandHandler,BypassHandler,
// ChatHandler,ItemHandler,ActionClickHandler,ActionShiftHandler,TargetHandler,PunishmentHandler,CommunityBoardHandler}.java (the eleven tables of handlers
// the game half dispatches through) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Skills;
using L2.GameServer.Skills.Targets;

namespace L2.GameServer.Handlers;

/// <summary>
/// The eleven handler registries of the reference, reachable from one service. The admin, voiced, user, bypass, chat, item, action-click, shift-click,
/// punishment and community-board tables are filled by the registration that adds the handlers that exist; the target table is the M6c table of the 34
/// skill target handlers, which is already built by <see cref="TargetHandlers"/> and is exposed here rather than rebuilt.
/// </summary>
public sealed class HandlerRegistries(
    HandlerRegistry<string, IAdminCommandHandler> admin,
    HandlerRegistry<string, IVoicedCommandHandler> voiced,
    HandlerRegistry<int, IUserCommandHandler> user,
    HandlerRegistry<string, IBypassHandler> bypass,
    HandlerRegistry<ChatType, IChatHandler> chat,
    HandlerRegistry<string, IItemHandler> item,
    HandlerRegistry<Type, IActionClickHandler> actionClick,
    HandlerRegistry<Type, IActionShiftHandler> actionShift,
    HandlerRegistry<string, IPunishmentHandler> punishment,
    HandlerRegistry<string, ICommunityBoardHandler> communityBoard,
    HandlerRegistry<TargetType, ITargetTypeHandler> target)
{
    /// <summary>The administrative commands, looked up by their <c>admin_</c> names.</summary>
    public HandlerRegistry<string, IAdminCommandHandler> Admin { get; } = admin;

    /// <summary>The voiced commands, looked up without their leading dot.</summary>
    public HandlerRegistry<string, IVoicedCommandHandler> Voiced { get; } = voiced;

    /// <summary>The user commands, looked up by protocol id.</summary>
    public HandlerRegistry<int, IUserCommandHandler> User { get; } = user;

    /// <summary>The server bypasses.</summary>
    public HandlerRegistry<string, IBypassHandler> Bypass { get; } = bypass;

    /// <summary>The chat channels, looked up by <see cref="ChatType"/>.</summary>
    public HandlerRegistry<ChatType, IChatHandler> Chat { get; } = chat;

    /// <summary>The item-use handlers, looked up by the item's handler name.</summary>
    public HandlerRegistry<string, IItemHandler> Item { get; } = item;

    /// <summary>The click handlers, looked up by the C# type of the object clicked.</summary>
    public HandlerRegistry<Type, IActionClickHandler> ActionClick { get; } = actionClick;

    /// <summary>The shift-click handlers, looked up by the C# type of the object clicked.</summary>
    public HandlerRegistry<Type, IActionShiftHandler> ActionShift { get; } = actionShift;

    /// <summary>The punishment handlers, looked up by the punishment's name.</summary>
    public HandlerRegistry<string, IPunishmentHandler> Punishment { get; } = punishment;

    /// <summary>The community board commands.</summary>
    public HandlerRegistry<string, ICommunityBoardHandler> CommunityBoard { get; } = communityBoard;

    /// <summary>The skill target handlers of M6c, looked up by <see cref="TargetType"/>.</summary>
    public HandlerRegistry<TargetType, ITargetTypeHandler> Target { get; } = target;

    /// <summary>
    /// The eleven empty tables, each with the key selector its handlers use. The registration that adds the handlers registers them into these tables, so a
    /// caller that builds the container in a test gets the same tables as the host.
    /// </summary>
    public static HandlerRegistries CreateEmpty() => new(
        new HandlerRegistry<string, IAdminCommandHandler>("admin commands", handler => handler.Keys, StringComparer.OrdinalIgnoreCase),
        new HandlerRegistry<string, IVoicedCommandHandler>("voiced commands", handler => handler.Keys, StringComparer.OrdinalIgnoreCase),
        new HandlerRegistry<int, IUserCommandHandler>("user commands", handler => handler.Keys),
        new HandlerRegistry<string, IBypassHandler>("bypasses", handler => handler.Keys, StringComparer.OrdinalIgnoreCase),
        new HandlerRegistry<ChatType, IChatHandler>("chat channels", handler => handler.Keys),
        new HandlerRegistry<string, IItemHandler>("item handlers", handler => handler.Keys, StringComparer.OrdinalIgnoreCase),
        new HandlerRegistry<Type, IActionClickHandler>("action clicks", handler => handler.Keys),
        new HandlerRegistry<Type, IActionShiftHandler>("shift clicks", handler => handler.Keys),
        new HandlerRegistry<string, IPunishmentHandler>("punishments", handler => handler.Keys, StringComparer.OrdinalIgnoreCase),
        new HandlerRegistry<string, ICommunityBoardHandler>("community board", handler => handler.Keys, StringComparer.OrdinalIgnoreCase),
        new HandlerRegistry<TargetType, ITargetTypeHandler>("skill targets", handler => [handler.TargetType]));
}
