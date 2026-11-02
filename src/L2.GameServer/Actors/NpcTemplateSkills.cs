#nullable enable
using L2.GameServer.Data;
using L2.GameServer.Skills;

namespace L2.GameServer.Actors;

/// <summary>
/// Gives a creature the skills its NPC template lists, as the reference's <c>Creature</c> constructor copies them from the template. Every skill becomes
/// known, and a passive one shapes the creature's stats when it is applied; that is what makes a monster's <c>HP Very High</c> and a servitor's template
/// skills count.
/// </summary>
/// <remarks>
/// A skill the datapack does not hold is skipped. A passive whose effect has no handler yet is known but not applied, so a template of a later wave does
/// not stop a creature from being created.
/// </remarks>
internal static class NpcTemplateSkills
{
    public static void Apply(Creature creature, NpcTemplate template, SkillTable skills)
    {
        foreach (var (id, level) in template.Skills)
        {
            if (skills.Find(id, level) is not { } skill)
            {
                continue;
            }

            creature.AddSkill(skill);
            if (!skill.IsPassive)
            {
                continue;
            }

            try
            {
                skill.ApplyEffects(creature, creature, self: false, passive: true, instant: false, abnormalTime: 0);
            }
            catch (NotSupportedException)
            {
                // The passive names an effect of a later wave; the skill is kept, and the effect is not.
            }
        }
    }
}
