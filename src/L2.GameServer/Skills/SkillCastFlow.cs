#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Creature.java (checkDoCastConditions, beginCast, the cast time, the reuse and the initial MP at the start, and the magic finalizer and callSkill, which spend the rest of the MP and apply the skill when the cast lands) and java/org/l2jmobius/gameserver/mechanics/skill/Skill.java (activateSkill, which applies the skill to its targets and spends the shots) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Items;
using L2.GameServer.Stats;
using L2.GameServer.Time;
using L2.GameServer.World;

namespace L2.GameServer.Skills;

/// <summary>Why a cast did not start.</summary>
public enum SkillCastRefusal
{
    /// <summary>The caster is dead.</summary>
    Dead,

    /// <summary>The skill is a passive, which is never cast.</summary>
    Passive,

    /// <summary>The caster is casting another skill.</summary>
    Busy,

    /// <summary>The skill is in its reuse delay.</summary>
    Reuse,

    /// <summary>The caster is muted, and the skill is a magic one.</summary>
    Muted,

    /// <summary>The caster has too little MP for the skill, the MP of its start included.</summary>
    NotEnoughMp,

    /// <summary>The caster has too little HP for the skill.</summary>
    NotEnoughHp,

    /// <summary>The caster does not hold the items the skill spends, such as the Spirit Ore of a summon.</summary>
    ItemMissing,

    /// <summary>A precondition of the skill's level does not hold for the caster and the target.</summary>
    Conditions,

    /// <summary>The skill needs a target that it does not reach.</summary>
    NoTarget,

    /// <summary>The target, or the point of a ground skill, is beyond the cast range.</summary>
    OutOfRange,
}

/// <summary>
/// The result of a cast that was asked for. A cast that started has a <see cref="Cast"/>; a refused one has a <see cref="Refusal"/>; and a toggle that was
/// running has been stopped, with <see cref="Toggled"/> set and neither of the others.
/// </summary>
public sealed record SkillCastStart(SkillCastRefusal? Refusal, SkillCast? Cast, bool Toggled = false)
{
    /// <summary>Whether the cast started.</summary>
    public bool Started => Cast is not null;
}

/// <summary>What a cast did when it landed.</summary>
/// <param name="Skill">The skill.</param>
/// <param name="Landed">Whether the skill took effect. It does not when the caster lacks the MP or the HP the skill spends at its landing.</param>
/// <param name="Reached">The objects the skill reached.</param>
public sealed record SkillCastOutcome(Skill Skill, bool Landed, IReadOnlyList<WorldObject> Reached);

/// <summary>
/// The casting of a skill: the checks and the timings when it starts, the spending of the MP and the HP, the application of the skill to its targets, and the
/// spending of the shots when it lands. The reference runs the landing as a scheduled task; the port keeps the cast on the creature and lands it in
/// <see cref="Tick"/>, which the <see cref="SkillCastTaskManager"/> calls on each game tick. A cast that started is queued with that task.
/// </summary>
/// <remarks>
/// Channelled skills are not cast yet: their loop comes later, and a skill that channels is refused with <see cref="NotSupportedException"/> rather than cast
/// as a single hit. The item a skill spends is checked and taken from the inventory of a character when the cast starts, as the reference does it, and a
/// character without it is refused. The cast range of a ground skill is checked against its point. The line of sight is not checked, because the port has
/// no geodata.
/// </remarks>
public static class SkillCastFlow
{
    /// <summary>
    /// Starts the cast of a skill. A toggle that is running is stopped instead. The skill's effects are made first, so a stub effect fails the cast before
    /// the caster changes anything.
    /// </summary>
    /// <param name="caster">The creature that casts.</param>
    /// <param name="skill">The skill, at the level the caster knows.</param>
    /// <param name="target">The creature the caster has chosen, or null.</param>
    /// <param name="groundPoint">The point a ground skill is cast at, or null.</param>
    /// <exception cref="NotSupportedException">The skill channels, or has an effect with no handler yet.</exception>
    public static SkillCastStart Start(Creature caster, Skill skill, Creature? target, Location? groundPoint = null)
    {
        if (caster.IsDead)
        {
            return Refused(SkillCastRefusal.Dead);
        }

        if (skill.IsPassive)
        {
            return Refused(SkillCastRefusal.Passive);
        }

        if (skill.IsChanneling)
        {
            throw new NotSupportedException($"The skill {skill.Id} channels, and the channelling loop is not ported yet.");
        }

        skill.EnsureEffects();
        if (skill.IsToggle && caster.Effects.IsAffectedBySkill(skill.Id))
        {
            caster.Effects.StopSkillEffects(SkillFinishType.Removed, skill);
            return new SkillCastStart(null, null, Toggled: true);
        }

        if (caster.IsCastingNow)
        {
            // The reference queues a character's skill that is asked for during a cast, and refuses the request for now. The same skill again, and one in
            // its reuse delay, are refused and not queued.
            if (caster is Player queuer && caster.Cast is { } running && running.Skill.Id != skill.Id && !caster.IsSkillDisabled(skill))
            {
                queuer.QueuedSkill = skill;
            }

            return Refused(SkillCastRefusal.Busy);
        }

        // A request that starts a cast clears the queue, as the reference's useMagic does before its checks.
        if (caster is Player starter)
        {
            starter.QueuedSkill = null;
        }

        if (caster.IsSkillDisabled(skill))
        {
            return Refused(SkillCastRefusal.Reuse);
        }

        if (skill.IsMagic && !skill.IsStatic && caster.Effects.IsAffected(EffectFlagKind.Muted))
        {
            return Refused(SkillCastRefusal.Muted);
        }

        if (caster.CurrentMp < caster.MpConsumeOf(skill) + caster.MpInitialConsumeOf(skill))
        {
            return Refused(SkillCastRefusal.NotEnoughMp);
        }

        if (caster.CurrentHp <= skill.HpConsume)
        {
            return Refused(SkillCastRefusal.NotEnoughHp);
        }

        // A character spends the item the skill names, and a creature with no inventory spends nothing, as the reference's checks read it.
        if (skill.ItemConsumeCount > 0 && caster is Player spender && spender.Inventory.GetItemCount(skill.ItemConsumeId) < skill.ItemConsumeCount)
        {
            return Refused(SkillCastRefusal.ItemMissing);
        }

        if (!skill.CheckConditions(caster, target))
        {
            return Refused(SkillCastRefusal.Conditions);
        }

        var targets = skill.GetTargetList(caster, onlyFirst: false, target, groundPoint);
        var castTarget = ChooseTarget(caster, skill, target, targets);
        if (castTarget is null)
        {
            return Refused(SkillCastRefusal.NoTarget);
        }

        if (!InCastRange(caster, skill, castTarget, groundPoint))
        {
            return Refused(SkillCastRefusal.OutOfRange);
        }

        caster.NotifySkillUse(skill, castTarget);

        // The stop of the effects that end on an action comes first, as the reference's beginCast does it.
        caster.Effects.StopEffectsOnAction();

        var skillTime = CastTime(caster, skill);
        var landTick = caster.Registry.Clock.GameTicks + (skillTime / GameTimeTaskManager.MillisInTick);
        var initialMp = caster.MpInitialConsumeOf(skill);
        if (initialMp > 0)
        {
            caster.ReduceCurrentMp(initialMp);
        }

        if (skill.ItemConsumeCount > 0 && caster is Player payer)
        {
            payer.Inventory.ConsumeItem(skill.ItemConsumeId, skill.ItemConsumeCount);
        }

        StartReuse(caster, skill);
        caster.Cast = new SkillCast(skill, castTarget, groundPoint, targets, landTick, InterruptTick: landTick - 2);
        caster.Registry.Casts.Enqueue(caster);
        return new SkillCastStart(null, caster.Cast);
    }

    /// <summary>
    /// Lands the cast of a creature if its tick has come: the rest of the MP and the HP are spent, and the skill is applied to its targets. A cast whose
    /// caster lacks the MP at the landing does not land, as the reference's magic finalizer aborts it. Returns null when there is no cast due.
    /// </summary>
    public static SkillCastOutcome? Tick(Creature caster)
    {
        if (caster.Cast is not { } cast || caster.Registry.Clock.GameTicks < cast.LandTick)
        {
            return null;
        }

        caster.Cast = null;
        var skill = cast.Skill;
        if (caster.IsDead)
        {
            return new SkillCastOutcome(skill, Landed: false, Reached: []);
        }

        var mpConsume = caster.MpConsumeOf(skill);
        if (mpConsume > 0)
        {
            if (mpConsume > caster.CurrentMp)
            {
                return new SkillCastOutcome(skill, Landed: false, Reached: []);
            }

            caster.ReduceCurrentMp(mpConsume);
        }

        if (skill.HpConsume > 0)
        {
            caster.ReduceCurrentHp(skill.HpConsume, caster, skill);
        }

        CallSkill(caster, skill, cast.Targets);
        StartQueued(caster);
        return new SkillCastOutcome(skill, Landed: true, Reached: cast.Targets);
    }

    /// <summary>
    /// Starts the skill a character asked for while the cast that just landed was under way. The skill takes the character's current target, as the
    /// reference's queued use does. A refusal is dropped, as the reference drops it; a skill the port cannot cast is dropped as the bridge refuses it.
    /// </summary>
    private static void StartQueued(Creature caster)
    {
        if (caster is not Player player || player.QueuedSkill is not { } queued)
        {
            return;
        }

        player.QueuedSkill = null;
        try
        {
            Start(caster, queued, caster.Target as Creature);
        }
        catch (NotSupportedException)
        {
            // The queued skill has a part the port does not run yet; it is dropped here, as the bridge drops a refused cast.
        }
    }

    /// <summary>
    /// The creature a cast is aimed at. The reference decides it by the kind of the skill: an aura and a ground skill are aimed at the caster, an area-summon
    /// skill at the caster's summon, a skill that reaches the caster or a group is aimed at the first object it reaches, and any other skill at the target
    /// the caster chose, or at the first object it reaches when it is a continuous buff or a heal.
    /// </summary>
    private static Creature? ChooseTarget(Creature caster, Skill skill, Creature? target, IReadOnlyList<WorldObject> targets)
    {
        switch (skill.TargetType)
        {
            case TargetType.AreaSummon:
                return (caster as Player)?.Summon;
            case TargetType.Aura:
            case TargetType.AuraCorpseMob:
            case TargetType.FrontAura:
            case TargetType.BehindAura:
            case TargetType.Ground:
            case TargetType.AuraFriendly:
                return caster;
        }

        if (targets.Count == 0)
        {
            return null;
        }

        return ReachesFirstTarget(skill) ? targets[0] as Creature : target;
    }

    /// <summary>
    /// Whether the cast is aimed at the first object the skill reaches. The reference does it for the kinds that reach the caster or a group, and for a
    /// continuous buff or a heal, which need no chosen target.
    /// </summary>
    private static bool ReachesFirstTarget(Skill skill) => skill.TargetType is TargetType.Self or TargetType.Pet or TargetType.Servitor or TargetType.Summon
        or TargetType.OwnerPet or TargetType.Party or TargetType.Clan or TargetType.PartyClan or TargetType.CommandChannel
        || (skill.IsContinuous && !skill.IsDebuff) || skill.HasEffectType(EffectType.Cpheal) || skill.HasEffectType(EffectType.Heal);

    /// <summary>
    /// Whether the cast is within range: the skill's cast range, measured from the caster to the target's edge, or to the point of a ground skill. A skill
    /// of range zero or less has no range.
    /// </summary>
    private static bool InCastRange(Creature caster, Skill skill, Creature castTarget, Location? groundPoint)
    {
        if (skill.CastRange <= 0 || ReferenceEquals(castTarget, caster))
        {
            return true;
        }

        if (groundPoint is { } point)
        {
            var dx = caster.X - point.X;
            var dy = caster.Y - point.Y;
            return Math.Sqrt((dx * dx) + (dy * dy)) <= skill.CastRange;
        }

        var distance = caster.CalculateDistance2D(castTarget) - caster.CollisionRadius - castTarget.CollisionRadius;
        return distance <= skill.CastRange;
    }

    /// <summary>
    /// The time the cast takes, in milliseconds: the hit time and the cool time, through the attack speed for a skill that is not static, and cut by 40 per cent
    /// for a magic skill with a spiritshot charged. It is at least 550 ms for a magic skill and 500 ms for a physical one whose base time is that long.
    /// </summary>
    private static int CastTime(Creature caster, Skill skill)
    {
        var baseTime = skill.HitTime + skill.CoolTime;
        var skillTime = baseTime;
        if (!skill.IsStatic)
        {
            skillTime = Formulas.CalcAtkSpd(caster, skill, skillTime);
        }

        if (skill.IsMagic && (caster.IsChargedShot(ShotType.SpiritShot) || caster.IsChargedShot(ShotType.BlessedSpiritShot)))
        {
            skillTime = (int)(0.6 * skillTime);
        }

        // The client cannot show a shorter cast animation than these.
        if (skill.IsMagic && baseTime > 550 && skillTime < 550)
        {
            skillTime = 550;
        }
        else if (!skill.IsStatic && baseTime >= 500 && skillTime < 500)
        {
            skillTime = 500;
        }

        return skillTime;
    }

    /// <summary>
    /// Starts the reuse delay of the skill, when it is longer than ten milliseconds. The reuse is read through the rate of its kind, scaled for a character by
    /// its class, and a skill mastery brings it down to a tenth of a second.
    /// </summary>
    private static void StartReuse(Creature caster, Skill skill)
    {
        var reuse = skill.ReuseDelay;
        if (!skill.StaticReuse && !skill.IsStatic)
        {
            var rate = skill.IsMagic ? Stat.MagicReuseRate : skill.IsPhysical ? Stat.PReuse : Stat.DanceReuse;
            reuse = (int)(reuse * caster.CalcStat(rate, 1, null, null));
        }

        if (caster is Playable && caster.BalanceClassId is { } classId)
        {
            reuse = (int)(reuse * caster.Combat.ClassBalance.Multiplier(ClassBalanceKey.SkillReuseMultipliers, classId));
        }

        if (reuse > 10)
        {
            if (Formulas.CalcSkillMastery(caster, skill))
            {
                reuse = 100;
            }

            caster.DisableSkill(skill, reuse);
        }
    }

    /// <summary>
    /// Calls the skill when it lands. A toggle that is already running is not called again, and a skill with no target reaches nothing.
    /// </summary>
    private static void CallSkill(Creature caster, Skill skill, IReadOnlyList<WorldObject> targets)
    {
        if (skill.IsToggle && caster.Effects.IsAffectedBySkill(skill.Id))
        {
            return;
        }

        if (targets.Count == 0)
        {
            return;
        }

        ActivateSkill(caster, skill, targets);
    }

    /// <summary>
    /// Casts a skill that another skill's effect triggers, as the reference's <c>makeTriggerCast</c> does. The caster spends nothing and waits for no cast
    /// time: the skill's conditions and its reuse are the checks, and a dead caster casts nothing. The skill reaches the targets of its own target type from
    /// the target given, and lands at once. The broadcast of the cast is not ported, and the reference's check of the PvP rule of a trigger is off in the
    /// shipped configuration, so it is not made.
    /// </summary>
    public static void MakeTriggerCast(Creature caster, Skill skill, Creature target)
    {
        skill.EnsureEffects();
        if (caster.IsDead || caster.IsSkillDisabled(skill) || !skill.CheckConditions(caster, target))
        {
            return;
        }

        if (skill.ReuseDelay > 0)
        {
            caster.DisableSkill(skill, skill.ReuseDelay);
        }

        var targets = skill.GetTargetList(caster, onlyFirst: false, target);
        if (targets.Count > 0)
        {
            ActivateSkill(caster, skill, targets);
        }
    }

    /// <summary>
    /// Applies the skill to each target, then to the caster for the skill's self effects, and spends the shot the skill uses. A target that reflects the skill
    /// sends its effects back to the caster. A suicide skill kills its caster last, as the reference's activateSkill does.
    /// </summary>
    private static void ActivateSkill(Creature caster, Skill skill, IReadOnlyList<WorldObject> targets)
    {
        foreach (var target in targets.OfType<Creature>())
        {
            if (Formulas.CalcBuffDebuffReflection(target, skill))
            {
                skill.ApplyReflectedEffects(caster, target);
            }
            else
            {
                skill.ApplyEffects(caster, target, instant: true, abnormalTime: 0);
            }
        }

        if (skill.HasEffects(EffectScope.Self))
        {
            if (caster.Effects.IsAffectedBySkill(skill.Id))
            {
                caster.Effects.StopSkillEffects(SkillFinishType.Removed, skill);
            }

            skill.ApplyEffects(caster, caster, self: true, passive: false, instant: true, abnormalTime: 0);
        }

        if (skill.UseSpiritShot)
        {
            caster.UnchargeShot(caster.IsChargedShot(ShotType.BlessedSpiritShot) ? ShotType.BlessedSpiritShot : ShotType.SpiritShot);
        }
        else if (skill.UseSoulShot)
        {
            caster.UnchargeShot(ShotType.SoulShot);
        }

        if (skill.IsSuicideAttack)
        {
            caster.Die();
        }
    }

    private static SkillCastStart Refused(SkillCastRefusal refusal) => new(refusal, null);
}
