#nullable enable
namespace L2.GameServer.Characters;

/// <summary>
/// One skill a character learned, as <c>character_skills</c> keeps it: the skill's id and the level it knows. The reference also stores the class index of
/// the skill; the port has no dual class, so the store writes the first class's index, zero.
/// </summary>
/// <param name="SkillId">The skill's id.</param>
/// <param name="SkillLevel">The level the character knows.</param>
public sealed record StoredSkill(int SkillId, int SkillLevel);
