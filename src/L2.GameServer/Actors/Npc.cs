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
    public Npc(WorldRegistry registry, int objectId, string name, NpcTemplate template)
        : base(registry, objectId, name, NpcBaseStats.From(template), template.Level)
    {
        Template = template;
        foreach (var (stat, calculator) in BaseCurves.ForNpc)
        {
            Stats.SetCalculator(stat, calculator);
        }
    }

    /// <summary>The template the monster was made from.</summary>
    public NpcTemplate Template { get; }

    public int TemplateId => Template.Id;

    /// <summary>A raid boss and a grand boss are raids. The raid multipliers of the formulas apply to them.</summary>
    public override bool IsRaid => Template.Type is "RaidBoss" or "GrandBoss";
}
