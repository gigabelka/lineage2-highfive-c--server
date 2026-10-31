#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/skill/EffectScope.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Documents;

/// <summary>
/// The part of a skill an effect is attached to. An effect in a plain <c>effects</c> block goes to <see cref="General"/>, or to <see cref="Passive"/>
/// when the skill is passive.
/// </summary>
public enum EffectScope
{
    General,
    Start,
    Self,
    Passive,
    Channeling,
    Pvp,
    Pve,
    End,
}
