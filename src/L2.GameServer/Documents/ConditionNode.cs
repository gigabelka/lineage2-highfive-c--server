#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/DocumentBase.java (the condition trees that parseCondition builds from the and, or, not, player, target, using and game elements) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Documents;

/// <summary>The element that holds the attribute checks of a condition.</summary>
public enum ConditionScope
{
    Player,
    Target,
    Using,
    Game,
}

/// <summary>
/// A condition as the datapack writes it. The parser keeps the names and the values of the checks; what a check does is decided by its entry in the
/// condition registry, which is where a name the port does not know is reported.
/// </summary>
public abstract record ConditionNode;

/// <summary>All of its conditions hold: the <c>and</c> element, and the attributes of one element joined together.</summary>
public sealed record ConditionAll(IReadOnlyList<ConditionNode> Conditions) : ConditionNode;

/// <summary>One of its conditions holds: the <c>or</c> element.</summary>
public sealed record ConditionAny(IReadOnlyList<ConditionNode> Conditions) : ConditionNode;

/// <summary>The condition does not hold: the <c>not</c> element.</summary>
public sealed record ConditionNot(ConditionNode Condition) : ConditionNode;

/// <summary>
/// One attribute of a <c>player</c>, <c>target</c>, <c>using</c> or <c>game</c> element. The name is as the datapack writes it, and the value is the text
/// after table references are resolved.
/// </summary>
public sealed record ConditionCheck(ConditionScope Scope, string Name, string Value) : ConditionNode;

/// <summary>
/// A <c>conditions</c> element: the condition, and the message the client shows when it does not hold. <see cref="MessageId"/> is a system message
/// id, and <see cref="AddName"/> asks for the name of the skill or item to be added to that message.
/// </summary>
public sealed record ConditionBlock(ConditionNode Condition, string? Message, int? MessageId, bool AddName);
