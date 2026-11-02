#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Player.java (addSkill with store, removeSkill and restoreSkills, which keep a
// learned skill in the character_skills table) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Skills;

namespace L2.GameServer.Actors;

/// <summary>
/// The skills a character learned, as the store keeps them. The reference writes each learned skill to <c>character_skills</c> when it is added; the port
/// writes them with the rest of the character, so a learned skill is told apart from the temporary ones an item, a set or a penalty gives.
/// </summary>
public sealed partial class Player
{
    private readonly Dictionary<int, Skill> _learnedSkills = [];

    /// <summary>
    /// The skills the character learned, one entry per id, which the store writes and the client's skill list shows. The temporary skills of a worn item,
    /// of an armour set and of a penalty are not among them, as the reference does not store those either.
    /// </summary>
    public IEnumerable<Skill> LearnedSkills => _learnedSkills.Values;

    /// <summary>
    /// Makes the character learn a skill and keeps it with the character, as the reference's <c>addSkill(skill, true)</c> does. A level of the same skill
    /// that it knew is replaced. A passive is applied at once; the reference's <c>addSkill</c> does the same, and a class-learned passive that is not
    /// applied leaves its stat functions out (Boost Mana's maximum MP was missing that way).
    /// </summary>
    /// <remarks>
    /// A passive whose effect has no handler yet is still known: its application is skipped rather than allowed to stop a character from loading, as the
    /// skill's effects are created on first use.
    /// </remarks>
    public void LearnSkill(Skill skill)
    {
        AddSkill(skill);
        _learnedSkills[skill.Id] = skill;
        if (skill.IsPassive)
        {
            try
            {
                skill.ApplyEffects(this, this, self: false, passive: true, instant: false, abnormalTime: 0);
            }
            catch (NotSupportedException)
            {
                // The passive names an effect of a later wave; the skill is kept, and the effect is not.
            }
        }
    }

    /// <summary>
    /// Takes a learned skill away from the character, as the reference's <c>removeSkill</c> does when it also deletes the row. A skill the character did
    /// not learn is still taken out of its known skills, so a temporary one goes with it.
    /// </summary>
    public void ForgetSkill(int skillId)
    {
        RemoveSkill(skillId);
        _learnedSkills.Remove(skillId);
    }
}
