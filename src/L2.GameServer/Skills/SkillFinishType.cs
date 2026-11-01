#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/skill/enums/SkillFinishType.java (how an effect ends, which decides the message and whether the end effects run) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Skills;

/// <summary>
/// How an effect ends. <see cref="Normal"/> is the time running out, and runs the skill's end effects. <see cref="Removed"/> is a removal by another
/// effect or a dispel, and runs none. <see cref="Silent"/> ends without a message.
/// </summary>
public enum SkillFinishType
{
    Normal,
    Removed,
    Silent,
}
