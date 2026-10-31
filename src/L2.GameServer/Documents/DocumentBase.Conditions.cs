#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/DocumentBase.java (parseCondition, the parseLogic methods and the attribute readers of the player, target, using and game elements, which build the condition trees) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Documents;

public abstract partial class DocumentBase
{
    /// <summary>
    /// The condition of the first child of <paramref name="parent"/> that is not a <c>value</c>, or null when that child names no condition. The
    /// reference reads a condition this way for a func, an effect and a skill's own <c>conditions</c> block.
    /// </summary>
    protected ConditionNode? ParseFirstCondition(XElement parent, ParseContext context)
    {
        var first = parent.Elements().FirstOrDefault(child => !IsElement(child, "value"));
        return first is null ? null : ParseConditionElement(first, context);
    }

    /// <summary>
    /// Reads a <c>conditions</c> element. Its <c>msg</c> attribute is the message the client shows when the condition fails. Its <c>msgId</c> is a
    /// system message id, and <c>addName</c> asks for the name to be added to it when the id is above zero. A block with no condition gives null.
    /// </summary>
    protected ConditionBlock? ParseConditionBlock(XElement element, ParseContext context)
    {
        if (ParseFirstCondition(element, context) is not { } condition)
        {
            return null;
        }

        if (element.Attribute("msg") is { } message)
        {
            return new ConditionBlock(condition, message.Value, null, false);
        }

        if (element.Attribute("msgId") is { } messageId)
        {
            var id = ParseInteger(ResolveValue(messageId.Value, null, element), element);
            return new ConditionBlock(condition, null, id, element.Attribute("addName") is not null && id > 0);
        }

        return new ConditionBlock(condition, null, null, false);
    }

    /// <summary>
    /// The condition an element names: <c>and</c>, <c>or</c> and <c>not</c> hold other conditions, and <c>player</c>, <c>target</c>, <c>using</c> and
    /// <c>game</c> hold attribute checks. An element with another name gives null, as the reference's parseCondition does. Names are matched without
    /// regard to case.
    /// </summary>
    private ConditionNode? ParseConditionElement(XElement element, ParseContext context) =>
        element.Name.LocalName.ToLowerInvariant() switch
        {
            "and" => new ConditionAll(ParseOperands(element, context)),
            "or" => new ConditionAny(ParseOperands(element, context)),
            "not" => new ConditionNot(ParseNegated(element, context)),
            "player" => ParseAttributeChecks(ConditionScope.Player, element, context),
            "target" => ParseAttributeChecks(ConditionScope.Target, element, context),
            "using" => ParseAttributeChecks(ConditionScope.Using, element, context),
            "game" => ParseAttributeChecks(ConditionScope.Game, element, context),
            _ => null,
        };

    /// <summary>The conditions of an <c>and</c> or <c>or</c> element. Each child element must name a condition.</summary>
    private List<ConditionNode> ParseOperands(XElement element, ParseContext context)
    {
        var operands = new List<ConditionNode>();
        foreach (var child in element.Elements())
        {
            operands.Add(ParseConditionElement(child, context) ?? throw Unrecognized(child));
        }

        return operands;
    }

    /// <summary>The condition inside a <c>not</c> element: its first child element, which must name a condition.</summary>
    private ConditionNode ParseNegated(XElement element, ParseContext context)
    {
        var first = element.Elements().FirstOrDefault() ?? throw new InvalidDataException($"{XmlElementExtensions.Location(element)}: the not element holds no condition.");
        return ParseConditionElement(first, context) ?? throw Unrecognized(first);
    }

    /// <summary>
    /// The checks of one element, one per attribute, in the order they are written. Two or more are joined with and. An element with no attributes
    /// gives null.
    /// </summary>
    private ConditionNode? ParseAttributeChecks(ConditionScope scope, XElement element, ParseContext context)
    {
        var checks = element.Attributes()
            .Select(attribute => (ConditionNode)new ConditionCheck(scope, attribute.Name.LocalName, ResolveValue(attribute.Value, context.TableIndex, element)))
            .ToList();
        return checks.Count switch
        {
            0 => null,
            1 => checks[0],
            _ => new ConditionAll(checks),
        };
    }

    private static InvalidDataException Unrecognized(XElement element) =>
        new($"{XmlElementExtensions.Location(element)}: <{element.Name.LocalName}> names no condition.");
}
