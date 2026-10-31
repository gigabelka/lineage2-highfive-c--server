#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/DocumentSkill.java (the skill, its enchant routes, and the level each one makes) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Documents;

/// <summary>
/// One level of a skill: a base level, or one enchant step of a route. <see cref="Route"/> is 0 for a base level and 1 to 8 for an enchant level.
/// <see cref="Level"/> is the number the level carries in its set, so an enchant level of route 1 is 101 and the next one 102.
/// </summary>
public sealed record SkillTemplate(
    int SkillId,
    string Name,
    int Level,
    int Route,
    StatSet Set,
    IReadOnlyList<ConditionBlock> Conditions,
    IReadOnlyDictionary<EffectScope, IReadOnlyList<EffectTemplate>> Effects);

/// <summary>An enchant route of a skill: the enchant group that gives it, and the number of enchant steps it adds.</summary>
public sealed record EnchantRoute(int Route, int GroupId, int Levels);

/// <summary>
/// A skill as its file writes it: its id, its name, its base level count, the enchant routes its groups give, and every level it makes. The
/// <see cref="Templates"/> list holds the base levels first, then the levels of each route in route order.
/// </summary>
public sealed record SkillDefinition(int Id, string Name, int Levels, IReadOnlyList<EnchantRoute> EnchantRoutes, IReadOnlyList<SkillTemplate> Templates);
