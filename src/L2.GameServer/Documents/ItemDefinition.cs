#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/DocumentItem.java (the fields of one item element as the reader leaves them: its set, its funcs, its conditions and its capsuled items) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Items;

namespace L2.GameServer.Documents;

/// <summary>
/// One <c>item</c> element as the datapack writes it. <see cref="Set"/> holds the item's values, including the skill keys that the <c>skills</c> block
/// writes. <see cref="Funcs"/> are the stat funcs of its <c>stats</c> blocks, with the enchant funcs a weapon or an armour gets. <see cref="Conditions"/>
/// are its <c>conditions</c> blocks, and <see cref="CapsuledItems"/> its <c>capsuled_items</c>.
/// </summary>
public sealed record ItemDefinition(
    int Id,
    string Name,
    ItemKind Kind,
    StatSet Set,
    IReadOnlyList<FuncTemplate> Funcs,
    IReadOnlyList<ConditionBlock> Conditions,
    IReadOnlyList<ExtractableProduct> CapsuledItems);
