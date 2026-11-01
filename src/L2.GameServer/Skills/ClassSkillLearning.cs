#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/SkillTreeData.java (getAvailableSkills, with the automatic and the trainer skills of a class) and java/org/l2jmobius/gameserver/rl/AgentFactory.java (learnClassSkills) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;

namespace L2.GameServer.Skills;

/// <summary>
/// Teaches a character the skills of its class: the automatically learned ones and the ones a trainer teaches, as the reference does for an agent. The class's own
/// tree and the trees of the classes above it count, and a skill is taught at the highest level whose character level the character has reached.
/// </summary>
public static class ClassSkillLearning
{
    /// <summary>
    /// Teaches every skill of the character's class and of its parent classes that the class tree gives without a trainer's fee: the automatically learned
    /// ones and the ones a trainer teaches, which the reference takes too when it makes an agent. A skill the character already knows at the level, or a skill
    /// the datapack does not hold, is left out.
    /// </summary>
    /// <returns>The number of skills taught, or raised to a higher level.</returns>
    public static int LearnClassSkills(Player player, ClassSkillTrees trees, SkillTable skills)
    {
        var highest = new Dictionary<int, int>();
        for (int? classId = player.ClassId; classId is int id; classId = PlayerClasses.Find(id)?.ParentId)
        {
            foreach (var entry in trees.Find(id))
            {
                if ((entry.AutoGet || entry.LearnedByNpc) && entry.GetLevel <= player.Level && entry.SkillLevel > highest.GetValueOrDefault(entry.SkillId))
                {
                    highest[entry.SkillId] = entry.SkillLevel;
                }
            }
        }

        var learned = 0;
        foreach (var (skillId, level) in highest)
        {
            if (player.SkillLevel(skillId) >= level)
            {
                continue;
            }

            var skill = skills.Find(skillId, level);
            if (skill is null)
            {
                continue;
            }

            player.AddSkill(skill);
            learned++;
        }

        return learned;
    }
}
