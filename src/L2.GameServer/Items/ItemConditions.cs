#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/ItemTemplate.java (checkCondition and isConditionAttached, which the client's use of an
// item runs) and the client packet UseItem.java (the check of a carried item before it is used) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Skills;

namespace L2.GameServer.Items;

/// <summary>
/// The conditions of an item template, which the client's use of a carried item checks before it is worn or handed to its handler. The checks are the
/// datapack's and are the same ones a skill uses, so they are evaluated by <see cref="SkillConditions"/>; the item is the effector and the target, as the
/// reference passes the player twice.
/// </summary>
public static class ItemConditions
{
    /// <summary>Whether every condition of the item holds for the character.</summary>
    /// <exception cref="NotSupportedException">A condition has a check the port does not evaluate yet.</exception>
    public static bool Check(ItemTemplate item, Player player)
    {
        foreach (var block in item.UseConditions)
        {
            if (!SkillConditions.Check(block.Condition, player, player, skill: null))
            {
                return false;
            }
        }

        return true;
    }
}
