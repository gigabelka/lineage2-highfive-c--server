#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/instance/Servitor.java (the life time of a servitor, the item it takes at each interval, and its restore from the store) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Data;
using L2.GameServer.Stats;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// A servitor: the summon that a summoning skill makes from an NPC template of type Pet, such as the Human Wizard's Kat the Cat. It lasts for its life time,
/// and when the skill's effect asks for it, it takes an item from its owner at each interval. It is the summon that the bridge's observation reports as
/// the servitor of a character.
/// </summary>
public sealed class Servitor : Summon
{
    private int _consumeIntervalRemainingMs;

    /// <summary>Creates a servitor of a template, with its vitals full and its life time at the start.</summary>
    /// <param name="registry">The world the servitor is put into.</param>
    /// <param name="objectId">The object id of the servitor.</param>
    /// <param name="template">The NPC template the servitor is made from.</param>
    /// <param name="owner">The character that summons it.</param>
    /// <param name="referenceSkillId">The skill that summoned it, which the store keys it by.</param>
    /// <param name="lifeTimeMs">The life time of the servitor, in milliseconds.</param>
    public Servitor(WorldRegistry registry, int objectId, NpcTemplate template, Player owner, int referenceSkillId, int lifeTimeMs)
        : base(registry, objectId, template.Name, owner, NpcBaseStats.From(template), template.Level)
    {
        Template = template;
        ReferenceSkillId = referenceSkillId;
        LifeTimeMs = lifeTimeMs;
        LifeTimeRemainingMs = lifeTimeMs;
        foreach (var (stat, calculator) in BaseCurves.ForNpc)
        {
            Stats.SetCalculator(stat, calculator);
        }

        NpcTemplateSkills.Apply(this, template, registry.SkillTable);
        CurrentHp = MaxHp;
        CurrentMp = MaxMp;
    }

    /// <summary>The NPC template the servitor was made from.</summary>
    public NpcTemplate Template { get; }

    /// <summary>The skill that summoned the servitor. The store keeps the servitor under it, and a restore finds the skill again by it.</summary>
    public int ReferenceSkillId { get; }

    /// <summary>The life time the servitor was given, in milliseconds.</summary>
    public int LifeTimeMs { get; }

    /// <summary>The time the servitor has left, in milliseconds. It leaves when this runs out.</summary>
    public int LifeTimeRemainingMs { get; private set; }

    /// <summary>The item the servitor takes from its owner at each interval, or zero for none.</summary>
    public int ConsumeItemId { get; private set; }

    /// <summary>The number of <see cref="ConsumeItemId"/> taken at each interval.</summary>
    public int ConsumeItemCount { get; private set; }

    /// <summary>The time between two takings of the item, in milliseconds. Zero when the servitor takes nothing.</summary>
    public int ConsumeIntervalMs { get; private set; }

    /// <summary>
    /// The share of the experience the servitor's owner gets from a party's kill, as a multiplier of the owner's share. The summon effect gives it, and the
    /// reference gives a servitor one unless its effect says otherwise.
    /// </summary>
    public float ExpMultiplier { get; private set; } = 1;

    /// <inheritdoc />
    public override bool IsServitor => true;

    /// <summary>
    /// The elemental power of an attack: a servitor fights with its master's attributes, as the reference's <c>Servitor.getAttackElementValue</c> reads the
    /// owner's.
    /// </summary>
    public override int AttackElementValue(int element) => Owner.AttackElementValue(element);

    /// <summary>The elemental resistance: a servitor defends with its master's attributes, as its reference does.</summary>
    public override int DefenseElementValue(int element) => Owner.DefenseElementValue(element);

    /// <summary>
    /// Sets the item the servitor takes from its owner at each interval. The count is taken from the owner's inventory; when the owner has not enough, the
    /// servitor leaves.
    /// </summary>
    internal void SetItemConsumption(int itemId, int count, int intervalMs)
    {
        ConsumeItemId = itemId;
        ConsumeItemCount = count;
        ConsumeIntervalMs = intervalMs;
        _consumeIntervalRemainingMs = intervalMs;
    }

    /// <summary>Sets the share of the experience its owner gets from a kill, which the summon effect gives.</summary>
    internal void SetExpMultiplier(float multiplier) => ExpMultiplier = multiplier;

    /// <summary>Gives back the vitals and the time that a stored servitor had when its owner was saved.</summary>
    internal void Restore(double hp, double mp, int lifeTimeRemainingMs)
    {
        CurrentHp = Math.Min(hp, MaxHp);
        CurrentMp = Math.Min(mp, MaxMp);
        LifeTimeRemainingMs = lifeTimeRemainingMs;
    }

    /// <summary>
    /// Spends a span of the servitor's life. It returns false when the servitor must leave: its life time has run out, or its owner has not the item the
    /// interval takes. The time is counted down whether or not the servitor takes an item.
    /// </summary>
    /// <param name="elapsedMs">The time that has passed since the last call, in milliseconds.</param>
    internal bool Age(int elapsedMs)
    {
        LifeTimeRemainingMs -= elapsedMs;
        if (LifeTimeRemainingMs < 0)
        {
            return false;
        }

        if (ConsumeIntervalMs <= 0 || ConsumeItemId <= 0 || ConsumeItemCount <= 0)
        {
            return true;
        }

        _consumeIntervalRemainingMs -= elapsedMs;
        if (_consumeIntervalRemainingMs > 0)
        {
            return true;
        }

        if (!Owner.Inventory.ConsumeItem(ConsumeItemId, ConsumeItemCount))
        {
            return false;
        }

        _consumeIntervalRemainingMs = ConsumeIntervalMs;
        return true;
    }
}
