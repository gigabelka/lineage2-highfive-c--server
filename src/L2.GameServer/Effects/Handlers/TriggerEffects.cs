#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/effects/TriggerSkillByAvoid.java, TriggerSkillByDamageDealt.java, TriggerSkillByDamageReceived.java and TriggerSkillBySkill.java (the skills that a creature casts when it avoids an attack, deals or takes a hit, or starts a skill, with the chance and the targets the datapack gives) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Util;
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Items;
using L2.GameServer.Skills;
using L2.GameServer.Skills.Targets;

namespace L2.GameServer.Effects;

/// <summary>The parts the four trigger effects share: the trigger skill of an id and a level, the targets its target type picks, and the cast of it.</summary>
internal static class TriggerCasts
{
    /// <summary>The target type the datapack names, or the default of the reference when it names none.</summary>
    public static TargetType TargetTypeOf(EffectTemplate template, string defaultName) =>
        TargetTypes.Datapack.Parse(template.Parameters.Get("targetType") ?? defaultName);

    /// <summary>The handler of a target type. A type without a handler is refused when the effect is made, rather than skipped as the reference logs and skips it.</summary>
    /// <exception cref="NotSupportedException">The target type has no handler in the port.</exception>
    public static ITargetTypeHandler HandlerOf(TargetType targetType) =>
        TargetHandlers.Find(targetType) ?? throw new NotSupportedException($"The target type {targetType} has no handler in the port yet.");

    /// <summary>The trigger skill of an id and a level, or null when the datapack gives none, or the id or the level is zero.</summary>
    public static Skill? Find(Creature owner, int skillId, int skillLevel) =>
        skillId == 0 || skillLevel == 0 ? null : owner.Registry.SkillTable.Find(skillId, skillLevel);

    /// <summary>
    /// Casts the trigger on each creature that the handler picks from the owner and the other creature, except an invulnerable one. The owner is the caster
    /// of each cast, as the reference's <c>makeTriggerCast</c> is called on the creature that has the effect.
    /// </summary>
    public static void Cast(Creature owner, Skill? trigger, ITargetTypeHandler handler, Creature? other)
    {
        if (trigger is null)
        {
            return;
        }

        foreach (var target in handler.GetTargetList(new SkillTargetRequest(trigger, owner, false, other)))
        {
            if (target is Creature { IsInvul: false } creature)
            {
                SkillCastFlow.MakeTriggerCast(owner, trigger, creature);
            }
        }
    }
}

/// <summary>The attacker kinds that a trigger names with its <c>attackerType</c>, which are the classes the port has.</summary>
internal static class TriggerAttackers
{
    /// <summary>The test of a kind. A kind the port does not have is refused when the effect is made.</summary>
    /// <exception cref="NotSupportedException">The kind is not one of the classes the port has.</exception>
    public static Func<Creature, bool> Of(string? name) => (name ?? "Creature") switch
    {
        "Creature" => _ => true,
        "Playable" => creature => creature is Playable,
        "Attackable" => creature => creature is Attackable,
        "Player" => creature => creature is Player,
        var other => throw new NotSupportedException($"The attacker type {other} is not in the port yet."),
    };
}

/// <summary>
/// The weapon types a trigger names with its <c>allowWeapons</c>. The reference's "ALL", or an attribute it does not give, allows every attack and gives no
/// set; any other value is a list of weapon types, and the attacker must be using one of them.
/// </summary>
internal static class TriggerWeapons
{
    /// <summary>The set of the listed weapon types, or null when every attack is allowed.</summary>
    public static IReadOnlySet<WeaponType>? Of(string? names)
    {
        if (names is null || names.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return names.Split(',', StringSplitOptions.TrimEntries).Select(Parse).ToHashSet();
    }

    /// <summary>The weapon type of a datapack name. The names are the reference's enum names, which differ from the port's only in case.</summary>
    /// <exception cref="InvalidDataException">The name is not a weapon type.</exception>
    private static WeaponType Parse(string name) =>
        Enum.TryParse<WeaponType>(name, ignoreCase: true, out var type) ? type : throw new InvalidDataException($"The weapon type {name} is not one of the port's.");
}

/// <summary>
/// Casts a skill when the creature avoids a physical attack. The reference raises the avoid for a miss of a physical attack only, and never for a damage
/// over time, so neither does the port.
/// </summary>
public sealed class TriggerSkillByAvoid : Effect
{
    private readonly int _chance;
    private readonly int _skillId;
    private readonly int _skillLevel;
    private readonly ITargetTypeHandler _handler;

    public TriggerSkillByAvoid(EffectTemplate template)
        : base(template)
    {
        _chance = template.Parameters.GetInt("chance", 100);
        _skillId = template.Parameters.GetInt("skillId", 0);
        _skillLevel = template.Parameters.GetInt("skillLevel", 0);
        _handler = TriggerCasts.HandlerOf(TriggerCasts.TargetTypeOf(template, "ONE"));
    }

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill) => effected.AttackAvoided += OnAvoided;

    /// <inheritdoc />
    public override void OnExit(Creature effector, Creature effected, Skill skill) => effected.AttackAvoided -= OnAvoided;

    private void OnAvoided(AttackAvoidNotice notice)
    {
        var trigger = TriggerCasts.Find(notice.Target, _skillId, _skillLevel);
        if (notice.DamageOverTime || _chance == 0 || trigger is null || Rnd.Get(100) > _chance)
        {
            return;
        }

        TriggerCasts.Cast(notice.Target, trigger, _handler, notice.Attacker);
    }
}

/// <summary>
/// Casts a skill when the creature deals damage with a physical attack. The notice carries whether the hit was a critical one, which the datapack's
/// <c>isCritical</c> must match; the attacker's level, the damage, the attacker's weapon and the chance are checked as the reference checks them. The port
/// notifies a physical attack only, so a skill's damage never triggers it, as the reference does not notify it either.
/// </summary>
public sealed class TriggerSkillByDamageDealt : Effect
{
    private readonly int _minAttackerLevel;
    private readonly int _maxAttackerLevel;
    private readonly int _minDamage;
    private readonly int _chance;
    private readonly int _skillId;
    private readonly int _skillLevel;
    private readonly ITargetTypeHandler _handler;
    private readonly Func<Creature, bool> _attackerKind;
    private readonly bool _isCritical;
    private readonly bool _allowNormalAttack;
    private readonly bool _allowSkillAttack;
    private readonly IReadOnlySet<WeaponType>? _allowedWeapons;

    public TriggerSkillByDamageDealt(EffectTemplate template)
        : base(template)
    {
        _minAttackerLevel = template.Parameters.GetInt("minAttackerLevel", 1);
        _maxAttackerLevel = template.Parameters.GetInt("maxAttackerLevel", 127);
        _minDamage = template.Parameters.GetInt("minDamage", 1);
        _chance = template.Parameters.GetInt("chance", 100);
        _skillId = template.Parameters.GetInt("skillId", 0);
        _skillLevel = template.Parameters.GetInt("skillLevel", 1);
        _handler = TriggerCasts.HandlerOf(TriggerCasts.TargetTypeOf(template, "SELF"));
        _attackerKind = TriggerAttackers.Of(template.Parameters.Get("attackerType"));
        _isCritical = template.Parameters.GetBool("isCritical", false);
        _allowNormalAttack = template.Parameters.GetBool("allowNormalAttack", true);
        _allowSkillAttack = template.Parameters.GetBool("allowSkillAttack", false);
        _allowedWeapons = TriggerWeapons.Of(template.Parameters.Get("allowWeapons"));
    }

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill) => effected.DamageDealt += OnDamageDealt;

    /// <inheritdoc />
    public override void OnExit(Creature effector, Creature effected, Skill skill) => effected.DamageDealt -= OnDamageDealt;

    private void OnDamageDealt(DamageNotice notice)
    {
        var attacker = notice.Attacker;
        var trigger = TriggerCasts.Find(attacker, _skillId, _skillLevel);
        if (notice.DamageOverTime || _chance == 0 || trigger is null || (!_allowNormalAttack && !_allowSkillAttack))
        {
            return;
        }

        if (_isCritical != notice.Critical
            || (!_allowSkillAttack && notice.Skill is not null)
            || (!_allowNormalAttack && notice.Skill is null)
            || ReferenceEquals(attacker, notice.Target)
            || attacker.Level < _minAttackerLevel
            || attacker.Level > _maxAttackerLevel
            || notice.Damage < _minDamage
            || Rnd.Get(100) > _chance
            || !_attackerKind(attacker))
        {
            return;
        }

        // Without a weapon the attacker has none of the listed types, so an attacker that is not armed never triggers the skill.
        if (_allowedWeapons is not null && (!attacker.HasActiveWeapon || !_allowedWeapons.Contains(attacker.AttackType)))
        {
            return;
        }

        TriggerCasts.Cast(attacker, trigger, _handler, notice.Target);
    }
}

/// <summary>
/// Casts a skill when the creature takes damage from a physical attack. The target type <c>ONE</c> is refused: it needs the target the attacker chose, and the
/// port does not track an attacker's target before the AI of M7.
/// </summary>
/// <exception cref="NotSupportedException">The target type is <c>ONE</c>, or it has no handler in the port.</exception>
public sealed class TriggerSkillByDamageReceived : Effect
{
    private readonly int _minAttackerLevel;
    private readonly int _maxAttackerLevel;
    private readonly int _minDamage;
    private readonly int _chance;
    private readonly int _skillId;
    private readonly int _skillLevel;
    private readonly ITargetTypeHandler _handler;
    private readonly Func<Creature, bool> _attackerKind;

    public TriggerSkillByDamageReceived(EffectTemplate template)
        : base(template)
    {
        _minAttackerLevel = template.Parameters.GetInt("minAttackerLevel", 1);
        _maxAttackerLevel = template.Parameters.GetInt("maxAttackerLevel", 100);
        _minDamage = template.Parameters.GetInt("minDamage", 1);
        _chance = template.Parameters.GetInt("chance", 100);
        _skillId = template.Parameters.GetInt("skillId", 0);
        _skillLevel = template.Parameters.GetInt("skillLevel", 1);
        var targetType = TriggerCasts.TargetTypeOf(template, "SELF");
        if (targetType == TargetType.One)
        {
            throw new NotSupportedException("A trigger by damage received that reaches the attacker's chosen target needs the AI of M7, which tracks the target.");
        }

        _handler = TriggerCasts.HandlerOf(targetType);
        _attackerKind = TriggerAttackers.Of(template.Parameters.Get("attackerType"));
    }

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill) => effected.DamageReceived += OnDamageReceived;

    /// <inheritdoc />
    public override void OnExit(Creature effector, Creature effected, Skill skill) => effected.DamageReceived -= OnDamageReceived;

    private void OnDamageReceived(DamageNotice notice)
    {
        var owner = notice.Target;
        var trigger = TriggerCasts.Find(owner, _skillId, _skillLevel);
        if (notice.DamageOverTime || _chance == 0 || _skillLevel == 0 || ReferenceEquals(notice.Attacker, owner))
        {
            return;
        }

        if (notice.Attacker.Level < _minAttackerLevel
            || notice.Attacker.Level > _maxAttackerLevel
            || notice.Damage < _minDamage
            || Rnd.Get(100) > _chance
            || !_attackerKind(notice.Attacker))
        {
            return;
        }

        TriggerCasts.Cast(owner, trigger, _handler, notice.Attacker);
    }
}

/// <summary>
/// Casts a skill when the creature starts a skill that the datapack names with <c>castSkillId</c>. The skill that starts is checked by its id only, and the
/// trigger reaches the targets its target type picks from the caster and the target of the cast.
/// </summary>
public sealed class TriggerSkillBySkill : Effect
{
    private readonly int _castSkillId;
    private readonly int _chance;
    private readonly int _skillId;
    private readonly int _skillLevel;
    private readonly ITargetTypeHandler _handler;

    public TriggerSkillBySkill(EffectTemplate template)
        : base(template)
    {
        _castSkillId = template.Parameters.GetInt("castSkillId", 0);
        _chance = template.Parameters.GetInt("chance", 100);
        _skillId = template.Parameters.GetInt("skillId", 0);
        _skillLevel = template.Parameters.GetInt("skillLevel", 0);
        _handler = TriggerCasts.HandlerOf(TriggerCasts.TargetTypeOf(template, "ONE"));
    }

    /// <inheritdoc />
    public override void OnStart(Creature effector, Creature effected, Skill skill) => effected.SkillUsed += OnSkillUsed;

    /// <inheritdoc />
    public override void OnExit(Creature effector, Creature effected, Skill skill) => effected.SkillUsed -= OnSkillUsed;

    private void OnSkillUsed(SkillUseNotice notice)
    {
        if (_castSkillId == 0 || notice.Skill.Id != _castSkillId || _chance == 0)
        {
            return;
        }

        var trigger = TriggerCasts.Find(notice.Caster, _skillId, _skillLevel);
        if (trigger is null || Rnd.Get(100) > _chance)
        {
            return;
        }

        TriggerCasts.Cast(notice.Caster, trigger, _handler, notice.Target);
    }
}
