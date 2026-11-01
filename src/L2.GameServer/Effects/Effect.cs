#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/effects/AbstractEffect.java (the base of every effect: its ticks, its funcs, and the hooks the skill and the effect list call) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Skills;
using L2.GameServer.Stats;

namespace L2.GameServer.Effects;

/// <summary>
/// One effect of a skill, as the datapack names it: <c>&lt;effect name="Heal" .../&gt;</c>. The static part of the effect, its type, its flags and whether
/// it is instant, comes from <see cref="EffectCatalogue"/>. The hooks have the reference's defaults: an effect lands, can start, starts and exits as
/// nothing, and does not stop ticking. The handler of each effect (M6d) overrides the hooks it needs.
/// </summary>
public abstract class Effect
{
    private readonly EffectMetadata _metadata;

    /// <param name="template">The effect as the datapack writes it.</param>
    /// <exception cref="KeyNotFoundException">The datapack names an effect that the reference does not have.</exception>
    protected Effect(EffectTemplate template)
    {
        Template = template;
        _metadata = EffectCatalogue.Find(template.Name);
        FlagMask = EffectFlagMask.Of(_metadata.Flags);
        Ticks = template.Attributes.GetInt("ticks", 0);
    }

    /// <summary>The effect as the datapack writes it.</summary>
    public EffectTemplate Template { get; }

    /// <summary>The datapack name of the effect, which is the name of its handler.</summary>
    public string Name => Template.Name;

    /// <summary>What the effect does, for the category of the skill and the searches of the effect list.</summary>
    public EffectType Type => _metadata.Type;

    /// <summary>Whether the effect is applied once and never stays on the effect list.</summary>
    public bool IsInstant => _metadata.IsInstant;

    /// <summary>The number of ticks between two calls of <see cref="OnActionTime"/>, or 0 for an effect that does not tick.</summary>
    public int Ticks { get; }

    /// <summary>The flags the effect sets on its creature, as a mask.</summary>
    public int FlagMask { get; }

    /// <summary>
    /// Whether the effect's conditions pass for its effector and the creature it is applied to: the attach condition and the apply condition the datapack
    /// writes on the effect. A check the port does not evaluate throws <see cref="NotSupportedException"/>.
    /// </summary>
    public bool TestConditions(Creature effector, Creature effected, Skill skill) =>
        (Template.AttachCondition is null || SkillConditions.Check(Template.AttachCondition, effector, effected, skill))
        && (Template.ApplyCondition is null || SkillConditions.Check(Template.ApplyCondition, effector, effected, skill));

    /// <summary>
    /// The number of ticks the effect has, scaled by the tick ratio of <c>Player.ini</c>, as the reference's <c>getTicksMultiplier</c> computes it: a
    /// float, so the value is the reference's. The effect's damage or its cost per tick is its power times this.
    /// </summary>
    protected double TicksMultiplier(Creature creature) => (float)(Ticks * creature.Registry.Skills.EffectTickRatio) / 1000f;

    /// <summary>Whether an instant effect lands on the target. A continuous effect is not asked: its chance is the skill's.</summary>
    public virtual bool CalcSuccess(Creature effector, Creature effected, Skill skill) => true;

    /// <summary>Whether a continuous effect may start on the target.</summary>
    public virtual bool CanStart(Creature effector, Creature effected, Skill skill) => true;

    /// <summary>Called when the effect starts: at once for an instant effect, and when its buff joins the list for a continuous one.</summary>
    public virtual void OnStart(Creature effector, Creature effected, Skill skill)
    {
    }

    /// <summary>Called on each tick. Returns true for an effect that goes on for ever; false lets its skill's time decide.</summary>
    public virtual bool OnActionTime(Creature effector, Creature effected, Skill skill) => false;

    /// <summary>Called when the effect ends, for a continuous effect and not for an instant one.</summary>
    public virtual void OnExit(Creature effector, Creature effected, Skill skill)
    {
    }

    /// <summary>
    /// The stat functions of the effect. Each one is owned by this effect, so the list takes them back by the effect when the effect ends.
    /// </summary>
    /// <exception cref="NotSupportedException">A function has a condition, or is an enchant one.</exception>
    public IReadOnlyList<StatFunc> CreateStatFuncs()
    {
        if (Template.Funcs.Count == 0)
        {
            return [];
        }

        return Template.Funcs.Select(template => EffectFuncs.Create(template, this)).ToList();
    }

    public override string ToString() => $"Effect {Name}";
}
