#nullable enable
using L2.GameServer.Data;
using L2.GameServer.Stats;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// A non-player creature in the world, identified by its template. Its base values are the template's stats block, and its calculators are the
/// standard set of a monster with no skill, which every such monster shares.
/// </summary>
public class Npc : Creature
{
    /// <summary>The clan that a template may name to be in every clan, as the reference's generic clan.</summary>
    private const string GenericClan = "ALL";

    public Npc(WorldRegistry registry, int objectId, string name, NpcTemplate template)
        : base(registry, objectId, name, NpcBaseStats.From(template), template.Level)
    {
        Template = template;
        CollisionRadius = template.CollisionRadius;
        foreach (var (stat, calculator) in BaseCurves.ForNpc)
        {
            Stats.SetCalculator(stat, calculator);
        }

        NpcTemplateSkills.Apply(this, template, registry.SkillTable);
        CurrentHp = MaxHp;
        CurrentMp = MaxMp;
    }

    /// <summary>The template the monster was made from.</summary>
    public NpcTemplate Template { get; }

    public int TemplateId => Template.Id;

    /// <summary>The height of the body, in units, as the template's <c>collision</c> element gives it. The radius is <see cref="Creature.CollisionRadius"/>.</summary>
    public double CollisionHeight => Template.CollisionHeight;

    /// <summary>A raid boss and a grand boss are raids. The raid multipliers of the formulas apply to them.</summary>
    public override bool IsRaid => Template.Type is "RaidBoss" or "GrandBoss";

    /// <summary>The clans the template names, such as ORC. An NPC with none is in no clan.</summary>
    public IReadOnlySet<string> Clans => Template.Clans;

    /// <summary>
    /// Whether the other NPC is in a clan of this one, as the reference's Npc.isInMyClan reads it: the clan ALL is every clan, and otherwise the two need a
    /// clan in common. An NPC with no clan is in no clan.
    /// </summary>
    public bool IsInMyClan(Npc other)
    {
        if (Clans.Count == 0 || other.Clans.Count == 0)
        {
            return false;
        }

        return Clans.Contains(GenericClan) || other.Clans.Overlaps(Clans);
    }

}
