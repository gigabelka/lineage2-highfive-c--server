#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/EnchantSkillGroupsData.java (the group lookup that the skill document asks for each enchant route) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Documents;

/// <summary>
/// The enchant groups that the skill documents refer to by number. The reader that fills them is <c>L2.GameServer.Data.EnchantSkillGroups</c>; the
/// skill document needs only the number of steps a group holds, which is the number of levels its enchant route adds.
/// </summary>
public interface IEnchantSkillGroups
{
    /// <summary>The number of enchant steps in the group, or null when the datapack has no group with that id.</summary>
    int? GroupSize(int groupId);
}
