#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/enums/ItemSkillType.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Items;

/// <summary>
/// When an item grants a skill. The datapack writes the names as <c>NORMAL</c>, <c>ON_ENCHANT_4</c>, <c>ON_UNEQUIP</c>, <c>ON_CRITICAL_SKILL</c> and
/// <c>ON_MAGIC_SKILL</c>, and <c>ItemDocument</c> maps each to the set key that holds its skill.
/// </summary>
public enum ItemSkillType
{
    /// <summary>The skill the item grants while it is equipped.</summary>
    Normal,

    /// <summary>The skill at the fourth enchant of the item.</summary>
    OnEnchant4,

    /// <summary>The skill the item grants when it is taken off.</summary>
    OnUnequip,

    /// <summary>The skill that a critical hit with the item may cast, with its chance.</summary>
    OnCriticalSkill,

    /// <summary>The skill that a magic skill cast with the item may trigger, with its chance.</summary>
    OnMagicSkill,
}
