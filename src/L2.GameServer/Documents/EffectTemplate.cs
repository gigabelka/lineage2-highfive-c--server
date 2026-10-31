#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/DocumentBase.java (attachEffect and parseItemNode, which build the effect's attributes, parameters and RestorationRandom items) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Documents;

/// <summary>
/// An effect as the datapack writes it: <c>&lt;effect name="Heal" power="#power"/&gt;</c>. <see cref="Name"/> picks the effect handler, and
/// <see cref="Attributes"/> holds every attribute of the element with its table references resolved. <see cref="Parameters"/> holds the
/// <c>param</c> attributes and the child elements that carry the effect's own values. <see cref="Funcs"/> are the funcs written inside the effect.
/// </summary>
/// <param name="RestorationItems">
/// The items a <c>RestorationRandom</c> effect gives, grouped by their chance; null for any other effect, and for a restoration with no items at its level.
/// </param>
public sealed record EffectTemplate(
    string Name,
    StatSet Attributes,
    StatSet Parameters,
    IReadOnlyList<FuncTemplate> Funcs,
    ConditionNode? AttachCondition,
    ConditionNode? ApplyCondition,
    IReadOnlyList<RestorationGroup>? RestorationItems);

/// <summary>One <c>item</c> of a <c>RestorationRandom</c> effect that is rolled at <see cref="Chance"/> percent, with the items it gives.</summary>
public sealed record RestorationGroup(float Chance, IReadOnlyList<RestorationItem> Items);

/// <summary>An item a restoration gives: its id, its count, and the range of enchant it comes with.</summary>
public sealed record RestorationItem(int Id, long Count, int MinEnchant, int MaxEnchant);
