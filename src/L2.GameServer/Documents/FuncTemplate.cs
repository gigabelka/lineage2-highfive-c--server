#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/functions/FuncTemplate.java (the fields that a func element sets: its operation, its stat, its order, its value and its two conditions) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Documents;

/// <summary>
/// A stat function as the datapack writes it, for example <c>&lt;add stat="pAtk" order="0x40" val="10"/&gt;</c>. <see cref="Name"/> is the operation:
/// <c>add</c>, <c>sub</c>, <c>mul</c>, <c>div</c>, <c>set</c>, <c>share</c>, <c>enchant</c> or <c>enchanthp</c>. <see cref="Stat"/> is the stat's XML
/// name; the Stat enum of M5 resolves it. <see cref="AttachCondition"/> is the condition of the block the func sits in, and
/// <see cref="ApplyCondition"/> is the condition written inside the func.
/// </summary>
public sealed record FuncTemplate(string Name, string Stat, int Order, double Value, ConditionNode? AttachCondition, ConditionNode? ApplyCondition);
