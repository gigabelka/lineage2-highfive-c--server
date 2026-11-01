#nullable enable
namespace L2.GameServer.Characters;

/// <summary>
/// The servitor a character had out when it was last saved: the row of <c>character_summons</c>. The servitor is found again through the skill that summoned
/// it, and it comes back with the vitals and the time it had.
/// </summary>
/// <param name="SummonSkillId">The skill that summoned the servitor.</param>
/// <param name="CurHp">The HP the servitor had.</param>
/// <param name="CurMp">The MP the servitor had.</param>
/// <param name="LifeTimeMs">The time the servitor had left, in milliseconds.</param>
public sealed record StoredSummon(int SummonSkillId, int CurHp, int CurMp, int LifeTimeMs);
