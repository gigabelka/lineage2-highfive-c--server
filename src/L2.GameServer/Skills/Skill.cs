#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/skill/Skill.java (the fields a skill level reads from its datapack set, the predicates on them, the power, and the application of the effects by scope) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Util;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills.Targets;
using L2.GameServer.Stats;
using L2.GameServer.World;

namespace L2.GameServer.Skills;

/// <summary>
/// One level of a skill, read from its datapack set. It holds the fields the reference's <c>Skill</c> reads, the predicates the engine asks of them, and
/// the application of its effects. The reference reads a value and falls back to a default for each field that is missing; so does this, and the operate
/// type, which has no default, fails the load of the level that lacks it.
/// </summary>
/// <remarks>
/// Not ported here: the hero, Grand Master and clan flags, which come from the skill trees of those categories; the abnormal visual effects; the casting and
/// the targets, which come with M6c and the casting part of M6; the preconditions, which are evaluated from M6c on. The effects are created when they are
/// first applied, so a level whose effects have no handler yet can be read.
/// </remarks>
public sealed class Skill : IFormulaSkill
{
    private const int MagicPhysical = 0;
    private const int MagicMagic = 1;
    private const int MagicStatic = 2;
    private const int MagicDance = 3;
    private const int ModifyDurationFromLevel = 100;
    private const int ModifyDurationToLevel = 140;
    private const int SevenSignsFirstId = 4360;
    private const int SevenSignsLastId = 4367;
    private const int CaravansSecretMedicineId = 2341;
    private const int ServitorShareId = 1557;

    private readonly SkillTemplate _template;
    private readonly SkillSettings _settings;
    private readonly IEffectFactory _effectFactory;
    private readonly int _magic;
    private readonly HashSet<EffectType> _effectTypes;
    private Dictionary<EffectScope, IReadOnlyList<Effect>>? _effects;

    /// <param name="template">The level, as the datapack's skill document reads it.</param>
    /// <param name="settings">The duration and reuse overrides, and the abnormal state rates.</param>
    /// <param name="effectFactory">Creates the effects when they are first applied.</param>
    /// <exception cref="InvalidDataException">A field of the level does not match its datapack name, or an effect names no handler the reference has.</exception>
    public Skill(SkillTemplate template, SkillSettings settings, IEffectFactory effectFactory)
    {
        _template = template;
        _settings = settings;
        _effectFactory = effectFactory;
        var set = template.Set;

        Id = template.SkillId;
        Level = template.Level;
        DisplayId = set.GetInt("displayId", Id);
        DisplayLevel = set.GetInt("displayLevel", Level);
        Name = set.Get("name") ?? string.Empty;
        OperateType = SkillOperateTypes.Datapack.Parse(set.GetString("operateType"));
        _magic = set.GetInt("isMagic", MagicPhysical);
        TraitType = set.GetEnum("trait", TraitTypes.Datapack, TraitType.None);
        StaticReuse = set.GetBool("staticReuse", false);
        MpConsume = set.GetInt("mpConsume", 0);
        MpInitialConsume = set.GetInt("mpInitialConsume", 0);
        MpPerChanneling = set.GetInt("mpPerChanneling", MpConsume);
        HpConsume = set.GetInt("hpConsume", 0);
        ItemConsumeCount = set.GetInt("itemConsumeCount", 0);
        ItemConsumeId = set.GetInt("itemConsumeId", 0);
        CastRange = set.GetInt("castRange", -1);
        EffectRange = set.GetInt("effectRange", -1);
        AbnormalLevel = set.GetInt("abnormalLevel", 0);
        AbnormalType = set.GetEnum("abnormalType", AbnormalTypes.Datapack, AbnormalType.None);
        AbnormalTime = AbnormalTimeFrom(set.GetInt("abnormalTime", 0));
        IsAbnormalInstant = set.GetBool("abnormalInstant", false);
        Attribute = set.Get("attribute") ?? string.Empty;
        StayAfterDeath = set.GetBool("stayAfterDeath", false);
        StayOnSubclassChange = set.GetBool("stayOnSubclassChange", true);
        HitTime = set.GetInt("hitTime", 0);
        CoolTime = set.GetInt("coolTime", 0);
        IsDebuff = set.GetBool("isDebuff", false);
        IsRecoveryHerb = set.GetBool("isRecoveryHerb", false);
        Feed = set.GetInt("feed", 0);
        ReuseKey = SkillKey(Id, Level);
        ReuseDelay = settings.ReuseOverrides.TryGetValue(Id, out var reuse) ? reuse : set.GetInt("reuseDelay", 0);
        AffectRange = set.GetInt("affectRange", 0);
        AffectLimit = ParseAffectLimit(set.Get("affectLimit"));
        TargetType = set.GetEnum("targetType", TargetTypes.Datapack, TargetType.Self);
        Power = set.GetFloat("power", 0f);
        PvpPower = set.GetFloat("pvpPower", (float)Power);
        PvePower = set.GetFloat("pvePower", (float)Power);
        MagicLevel = set.GetInt("magicLevel", 0);
        LvlBonusRate = set.GetInt("lvlBonusRate", 0);
        ActivateRate = set.GetInt("activateRate", -1);
        MinChance = set.GetInt("minChance", settings.MinAbnormalStateSuccessRate);
        MaxChance = set.GetInt("maxChance", settings.MaxAbnormalStateSuccessRate);
        IgnoreShield = set.GetBool("ignoreShld", false);
        NextActionIsAttack = set.GetBool("nextActionAttack", false);
        RemovedOnAnyActionExceptMove = set.GetBool("removedOnAnyActionExceptMove", false);
        RemovedOnDamage = set.GetBool("removedOnDamage", false);
        BlockedInOlympiad = set.GetBool("blockedInOlympiad", false);
        Element = set.GetInt("element", -1);
        ElementPower = set.GetInt("elementPower", 0);
        BasicProperty = ParseBasicProperty(set.Get("basicProperty"));
        Overhit = set.GetBool("overHit", false);
        IsSuicideAttack = set.GetBool("isSuicideAttack", false);
        MinPledgeClass = set.GetInt("minPledgeClass", 0);
        ChargeConsume = set.GetInt("chargeConsume", 0);
        SoulMaxConsume = set.GetInt("soulMaxConsumeCount", 0);
        BlowChance = set.GetInt("blowChance", 0);
        BaseCritRate = set.GetInt("baseCritRate", 0);
        DirectHpDamage = set.GetBool("dmgDirectlyToHp", false);
        IsTriggeredSkill = set.GetBool("isTriggeredSkill", false);
        EffectPoint = set.GetInt("effectPoint", 0);
        FlyType = set.Get("flyType") is { } flyType ? FlyTypes.Datapack.Parse(flyType) : null;
        FlyRadius = set.GetInt("flyRadius", 0);
        FlyCourse = set.GetFloat("flyCourse", 0f);
        CanBeDispelled = set.GetBool("canBeDispeled", true);
        ExcludedFromCheck = set.GetBool("excludedFromCheck", false);
        SimultaneousCast = set.GetBool("simultaneousCast", false);
        Icon = set.Get("icon") ?? "icon.skill0000";
        ChannelingSkillId = set.GetInt("channelingSkillId", 0);
        ChannelingTickInterval = set.GetInt("channelingTickInterval", 2) * 1000;
        ChannelingTickInitialDelay = set.GetInt("channelingTickInitialDelay", ChannelingTickInterval / 1000) * 1000;
        IsPvPOnly = set.GetBool("isPvPOnly", false);
        _effectTypes = template.Effects.Values.SelectMany(effects => effects)
            .Select(effect => EffectCatalogue.Find(effect.Name).Type).ToHashSet();
    }

    /// <summary>The skill's id.</summary>
    public int Id { get; }

    /// <summary>The level, where an enchanted level is 101 or more.</summary>
    public int Level { get; }

    /// <summary>The id the client is shown, which is the skill's id unless the datapack shows another skill.</summary>
    public int DisplayId { get; }

    /// <summary>The level the client is shown.</summary>
    public int DisplayLevel { get; }

    /// <summary>The name of the skill, or an empty text.</summary>
    public string Name { get; }

    /// <summary>How the skill runs. The predicates on it answer whether it is active, continuous, passive, a toggle, or channelling.</summary>
    public SkillOperateType OperateType { get; }

    /// <summary>The trait of the skill's attack.</summary>
    public TraitType TraitType { get; }

    /// <summary>Whether the reuse delay is the same for every character, and does not change with the skill's reuse rate.</summary>
    public bool StaticReuse { get; }

    /// <summary>The MP consumed when the skill is cast.</summary>
    public int MpConsume { get; }

    /// <summary>The MP consumed when the skill starts, before the cast.</summary>
    public int MpInitialConsume { get; }

    /// <summary>The MP consumed on each tick of a channelled skill.</summary>
    public int MpPerChanneling { get; }

    /// <summary>The HP consumed when the skill is cast.</summary>
    public int HpConsume { get; }

    /// <summary>The number of the item the skill consumes.</summary>
    public int ItemConsumeCount { get; }

    /// <summary>The id of the item the skill consumes, or 0 for none.</summary>
    public int ItemConsumeId { get; }

    /// <summary>The cast range in units, or -1 for the datapack's default.</summary>
    public int CastRange { get; }

    /// <summary>The effect range in units, or -1 for the datapack's default.</summary>
    public int EffectRange { get; }

    /// <summary>The abnormal level: a stronger one replaces a weaker one of the same abnormal type.</summary>
    public int AbnormalLevel { get; }

    /// <summary>The abnormal type of the skill's effects, which is the key of stacking.</summary>
    public AbnormalType AbnormalType { get; }

    /// <summary>
    /// The abnormal time in seconds, after the duration override of <c>Player.ini</c>. The formulas adjust it for the target and the caster, and the buff keeps
    /// the adjusted value. A time that is not positive gives no end time.
    /// </summary>
    public int AbnormalTime { get; }

    /// <summary>Whether the abnormal state is instant: a herb, which is set aside rather than replaced.</summary>
    public bool IsAbnormalInstant { get; }

    /// <summary>The attribute the skill's attack has, or an empty text.</summary>
    public string Attribute { get; }

    /// <summary>Whether the effects of the skill stay on a creature that dies.</summary>
    public bool StayAfterDeath { get; }

    /// <summary>Whether the effects of the skill stay on a subclass change.</summary>
    public bool StayOnSubclassChange { get; }

    /// <summary>The time of the cast before the hit, in milliseconds.</summary>
    public int HitTime { get; }

    /// <summary>The time after the cast before the next action, in milliseconds.</summary>
    public int CoolTime { get; }

    /// <summary>Whether the skill is a debuff: its effects harm the target.</summary>
    public bool IsDebuff { get; }

    /// <summary>Whether the skill is a recovery herb, which keeps its buff on the list when it is replaced.</summary>
    public bool IsRecoveryHerb { get; }

    /// <summary>The feed a pet gets for the skill.</summary>
    public int Feed { get; }

    /// <summary>The key of the skill's level in the reuse table, which is <see cref="SkillKey"/>.</summary>
    public int ReuseKey { get; }

    /// <summary>The reuse delay in milliseconds, as the datapack writes it, after the override of <c>Player.ini</c> when it is on.</summary>
    public int ReuseDelay { get; }

    /// <summary>The range of the area the skill affects.</summary>
    public int AffectRange { get; }

    /// <summary>The percentages the area's targets are limited to, from the datapack's <c>affectLimit</c> of the form <c>a-b</c>; (0, 0) for none.</summary>
    public (int Low, int High) AffectLimit { get; }

    /// <summary>The targets the skill selects.</summary>
    public TargetType TargetType { get; }

    /// <summary>
    /// The power of the skill. The datapack's value is a float, and the port widens it to a double without a change, so the formulas get the reference's
    /// number, for example 1.2999999523162842 for 1.3.
    /// </summary>
    public double Power { get; }

    /// <summary>The power against a player, which the datapack may set apart from the power.</summary>
    public double PvpPower { get; }

    /// <summary>The power against a monster, which the datapack may set apart from the power.</summary>
    public double PvePower { get; }

    /// <summary>The magic level of the skill, which decides the chance of an effect that is magical.</summary>
    public int MagicLevel { get; }

    /// <summary>The bonus that each level above the target adds to the effect's chance, in per cent.</summary>
    public double LvlBonusRate { get; }

    /// <summary>The chance the effect has to land, or -1 for a skill that always lands.</summary>
    public int ActivateRate { get; }

    /// <summary>The lowest chance of the effects, in per cent.</summary>
    public double MinChance { get; }

    /// <summary>The highest chance of the effects, in per cent.</summary>
    public double MaxChance { get; }

    /// <summary>Whether the skill goes through a shield. A skill that ignores it is never blocked.</summary>
    public bool IgnoreShield { get; }

    /// <summary>Whether the next action of the caster is an attack.</summary>
    public bool NextActionIsAttack { get; }

    /// <summary>Whether the effects end on any action but a move.</summary>
    public bool RemovedOnAnyActionExceptMove { get; }

    /// <summary>Whether the effects end when the creature takes damage.</summary>
    public bool RemovedOnDamage { get; }

    /// <summary>Whether the skill is refused in the Olympiad.</summary>
    public bool BlockedInOlympiad { get; }

    /// <summary>The element of the skill, or -1 when it has none.</summary>
    public int Element { get; }

    /// <summary>The power the element adds to the skill.</summary>
    public int ElementPower { get; }

    /// <summary>The characteristic that resists the effects, or null when none does.</summary>
    public BaseStat? BasicProperty { get; }

    /// <summary>Whether the skill is an overhit: it deals its damage past the target's HP.</summary>
    public bool Overhit { get; }

    /// <summary>Whether the skill kills its caster.</summary>
    public bool IsSuicideAttack { get; }

    /// <summary>The lowest clan rank that may learn the skill.</summary>
    public int MinPledgeClass { get; }

    /// <summary>The charges the skill consumes.</summary>
    public int ChargeConsume { get; }

    /// <summary>The number of souls the skill consumes at most.</summary>
    public int SoulMaxConsume { get; }

    /// <summary>The chance of a blow, in per cent, before the characteristics.</summary>
    public double BlowChance { get; }

    /// <summary>The critical rate the skill gives, before the strength.</summary>
    public double BaseCritRate { get; }

    /// <summary>Whether the skill's damage goes straight to the HP, past the shield and the defence.</summary>
    public bool DirectHpDamage { get; }

    /// <summary>Whether the skill is triggered: it takes a triggered-buff slot instead of a buff slot.</summary>
    public bool IsTriggeredSkill { get; }

    /// <summary>The effect points: negative for a skill that harms its target, which the harm test reads.</summary>
    public int EffectPoint { get; }

    /// <summary>The kind of flight the skill gives its target, or null for none.</summary>
    public FlyType? FlyType { get; }

    /// <summary>The radius of the flight.</summary>
    public int FlyRadius { get; }

    /// <summary>The course of the flight.</summary>
    public float FlyCourse { get; }

    /// <summary>Whether the effects can be dispelled.</summary>
    public bool CanBeDispelled { get; }

    /// <summary>
    /// Whether a cancel or a steal may take the effects of the skill. A passive, a toggle, a debuff, a static skill (except the Caravan's Secret Medicine), a
    /// skill that cannot be dispelled and the Servitor Share are never taken. The reference also refuses the hero and the Grand Master skills, which the port's
    /// skill does not carry yet.
    /// </summary>
    public bool CanBeStolen => !IsPassive && !IsToggle && !IsDebuff && !(IsStatic && Id != CaravansSecretMedicineId) && CanBeDispelled && Id != ServitorShareId;

    /// <summary>Whether the skill is left out of the checks of its preconditions.</summary>
    public bool ExcludedFromCheck { get; }

    /// <summary>Whether the skill can be cast at the same time as another.</summary>
    public bool SimultaneousCast { get; }

    /// <summary>The icon the client shows, such as <c>icon.skill0000</c>.</summary>
    public string Icon { get; }

    /// <summary>The skill a channelled skill casts on each tick, or 0 for none.</summary>
    public int ChannelingSkillId { get; }

    /// <summary>The time before the first tick of a channelled skill, in milliseconds.</summary>
    public int ChannelingTickInitialDelay { get; }

    /// <summary>The time between the ticks of a channelled skill, in milliseconds.</summary>
    public int ChannelingTickInterval { get; }

    /// <summary>Whether the skill is usable only against a player.</summary>
    public bool IsPvPOnly { get; }

    /// <summary>The enchant route of the level: 0 for a base level, and 1 to 8 for an enchanted one.</summary>
    public int EnchantRoute => Level >= 100 ? Level / 100 : 0;

    /// <summary>The step of the enchant route, counted from 0, or -1 for a base level.</summary>
    public int EnchantStep => Level >= 100 ? (Level % 100) - 1 : -1;

    /// <summary>The key of a skill's level, the id times 1021 plus the level, which the reference uses in its reuse and its tables.</summary>
    public static int SkillKey(int skillId, int skillLevel) => (skillId * 1021) + skillLevel;

    /// <summary>The effects of the skill in a scope. They are created on the first call, and that call may fail for an effect with no handler yet.</summary>
    /// <exception cref="NotSupportedException">An effect has no handler yet.</exception>
    public IReadOnlyList<Effect> GetEffects(EffectScope scope)
    {
        _effects ??= CreateEffects();
        return _effects.GetValueOrDefault(scope, []);
    }

    /// <summary>Whether the skill has an effect in the scope.</summary>
    public bool HasEffects(EffectScope scope) => _template.Effects.TryGetValue(scope, out var effects) && effects.Count > 0;

    /// <summary>Whether the skill has an effect of the type. The type is read from the effect's datapack name, without creating the effect.</summary>
    public bool HasEffectType(EffectType type) => _effectTypes.Contains(type);

    /// <summary>Whether the skill deals damage: its effects are a magical or a physical attack, an HP drain, or a physical attack linked to the HP.</summary>
    public bool IsDamage => HasEffectType(EffectType.MagicalAttack) || HasEffectType(EffectType.HpDrain)
        || HasEffectType(EffectType.PhysicalAttack) || HasEffectType(EffectType.PhysicalAttackHpLink);

    /// <summary>Whether the skill affects an area: its target is an area or an aura, in any direction.</summary>
    public bool IsAoe => TargetType is TargetType.Area or TargetType.Aura or TargetType.BehindArea or TargetType.BehindAura
        or TargetType.FrontArea or TargetType.FrontAura;

    /// <summary>Whether the skill has an effect that harms its target. The target's invulnerability refuses such a skill.</summary>
    public bool HasNegativeEffect => EffectPoint < 0 && TargetType != TargetType.Self;

    /// <summary>Whether the skill is physical: a magic flag of 0.</summary>
    public bool IsPhysical => _magic == MagicPhysical;

    /// <summary>Whether the skill is magical: a magic flag of 1.</summary>
    public bool IsMagic => _magic == MagicMagic;

    /// <summary>Whether the skill is static: a magic flag of 2. A static skill is one the game gives by its nature.</summary>
    public bool IsStatic => _magic == MagicStatic;

    /// <summary>Whether the skill is a dance or a song: a magic flag of 3.</summary>
    public bool IsDance => _magic == MagicDance;

    /// <summary>Whether the skill is a passive: its operate type is P.</summary>
    public bool IsPassive => OperateType.IsPassive();

    /// <summary>Whether the skill is a toggle: its operate type is T.</summary>
    public bool IsToggle => OperateType.IsToggle();

    /// <summary>Whether the skill is active: cast by the player, which is every operate type but a passive and a toggle.</summary>
    public bool IsActive => OperateType.IsActive();

    /// <summary>Whether the skill goes on while its target is in effect: continuous, or self-continuous.</summary>
    public bool IsContinuous => OperateType.IsContinuous() || OperateType.IsSelfContinuous();

    /// <summary>Whether the skill is self-continuous: its operate type is A3.</summary>
    public bool IsSelfContinuous => OperateType.IsSelfContinuous();

    /// <summary>Whether the skill is channelled: its operate type is CA1 or CA5.</summary>
    public bool IsChanneling => OperateType.IsChanneling();

    /// <summary>Whether the skill is a healing potion, which takes no buff slot.</summary>
    public bool IsHealingPotionSkill => AbnormalType == AbnormalType.HpRecover;

    /// <summary>Whether the skill is a transformation.</summary>
    public bool IsTransformation => AbnormalType == AbnormalType.Transform;

    /// <summary>Whether the skill is one of the Seven Signs skills, which take no buff slot.</summary>
    public bool Is7Signs => Id is > SevenSignsFirstId and < SevenSignsLastId;

    /// <summary>Whether the skill spends the soulshot of its caster: a physical attack effect, as the reference's <c>useSoulShot</c> reads it.</summary>
    public bool UseSoulShot => HasEffectType(EffectType.PhysicalAttack) || HasEffectType(EffectType.PhysicalAttackHpLink);

    /// <summary>Whether the skill spends the spiritshot of its caster: a magic skill, a magic flag of 1, as the reference's <c>useSpiritShot</c> reads it.</summary>
    public bool UseSpiritShot => _magic == MagicMagic;

    /// <summary>
    /// Whether the skill's preconditions hold for its caster and the creature it is cast at. Every block of the level must hold. A check whose name the port
    /// does not evaluate yet throws <see cref="NotSupportedException"/>, from <see cref="SkillConditions"/>.
    /// </summary>
    public bool CheckConditions(Creature caster, Creature? target) =>
        _template.Conditions.All(block => SkillConditions.Check(block.Condition, caster, target, this));

    /// <summary>
    /// Creates the effects of the skill now. A skill whose effect has no handler throws here, before its caster changes anything, so a cast can be refused
    /// before it starts; the effects are otherwise created on the first use.
    /// </summary>
    /// <exception cref="NotSupportedException">An effect has no handler yet.</exception>
    public void EnsureEffects() => _effects ??= CreateEffects();

    /// <summary>Applies the effects of one scope to a buff. An instant effect lands at once; a continuous one joins the buff when it can start.</summary>
    /// <param name="scope">The scope to apply. A null scope applies nothing, which is how a target that is neither a monster nor a player gets no PvE or PvP effects.</param>
    public void ApplyEffectScope(EffectScope? scope, BuffInfo info, bool applyInstantEffects, bool addContinuousEffects)
    {
        if (scope is null)
        {
            return;
        }

        foreach (var effect in GetEffects(scope.Value))
        {
            if (!effect.TestConditions(info.Effector, info.Effected, this))
            {
                continue;
            }

            if (effect.IsInstant)
            {
                if (applyInstantEffects && effect.CalcSuccess(info.Effector, info.Effected, this))
                {
                    effect.OnStart(info.Effector, info.Effected, this);
                }
            }
            else if (addContinuousEffects && effect.CanStart(info.Effector, info.Effected, this))
            {
                info.AddEffect(effect);
            }
        }
    }

    /// <summary>Applies the skill to a target, with its own abnormal time when that is positive, and with the instant effects when asked.</summary>
    public void ApplyEffects(Creature effector, Creature effected, bool instant, int abnormalTime) =>
        ApplyEffects(effector, effected, self: false, passive: false, instant, abnormalTime);

    /// <summary>
    /// Applies the skill's effects. A target-side application gives the general effects, the PvE or PvP ones, and the channelling ones to the target, and
    /// makes the buff when it continues. A self application gives the self effects to the caster. A passive gives the passive effects to the caster for as
    /// long as it is known. A target that is invulnerable refuses a harmful skill, as the reference does.
    /// </summary>
    public void ApplyEffects(Creature effector, Creature? effected, bool self, bool passive, bool instant, int abnormalTime)
    {
        if (effected is null)
        {
            return;
        }

        if (!ReferenceEquals(effector, effected) && HasNegativeEffect && effected.IsInvul)
        {
            return;
        }

        var addContinuousEffects = !passive && (OperateType.IsToggle()
            || (OperateType.IsContinuous() && Formulas.CalcEffectSuccess(effector, effected, this)));
        if (!self && !passive)
        {
            var info = new BuffInfo(effector, effected, this);
            if (addContinuousEffects && abnormalTime > 0)
            {
                info.AbnormalTime = abnormalTime;
            }

            ApplyEffectScope(EffectScope.General, info, instant, addContinuousEffects);
            ApplyEffectScope(PvpOrPveScope(effector, effected), info, instant, addContinuousEffects);
            ApplyEffectScope(EffectScope.Channeling, info, instant, addContinuousEffects);
            if (addContinuousEffects)
            {
                effected.Effects.Add(info);
            }
        }

        if (self)
        {
            addContinuousEffects = !passive && (OperateType.IsToggle()
                || ((OperateType.IsContinuous() || OperateType.IsSelfContinuous()) && Formulas.CalcEffectSuccess(effector, effector, this)));
            var info = new BuffInfo(effector, effector, this);
            if (addContinuousEffects && abnormalTime > 0)
            {
                info.AbnormalTime = abnormalTime;
            }

            ApplyEffectScope(EffectScope.Self, info, instant, addContinuousEffects);
            if (addContinuousEffects && HasEffectType(EffectType.Buff))
            {
                info.Effector.Effects.Add(info);
            }
        }

        if (passive)
        {
            var info = new BuffInfo(effector, effector, this);
            ApplyEffectScope(EffectScope.Passive, info, applyInstantEffects: false, addContinuousEffects: true);
            effector.Effects.Add(info);
        }
    }

    /// <summary>
    /// Applies the skill to a target that reflects it, as the reference's activateSkill does: the target's effects go back to the caster, and the instant
    /// effects of the buff's scopes land on the target, with the caster as the effector.
    /// </summary>
    public void ApplyReflectedEffects(Creature caster, Creature target)
    {
        ApplyEffects(target, caster, instant: false, abnormalTime: 0);
        var info = new BuffInfo(caster, target, this);
        ApplyEffectScope(EffectScope.General, info, applyInstantEffects: true, addContinuousEffects: false);
        ApplyEffectScope(PvpOrPveScope(caster, target), info, applyInstantEffects: true, addContinuousEffects: false);
        ApplyEffectScope(EffectScope.Channeling, info, applyInstantEffects: true, addContinuousEffects: false);
    }

    /// <summary>The power a hit gets against the kind of target: the monster variant against a monster, the player one against a player.</summary>
    public double GetPower(bool isPvP, bool isPvE) => isPvE ? PvePower : isPvP ? PvpPower : Power;

    /// <summary>
    /// The power for an attacker and a target. A death link is stronger the less HP the attacker has, and a physical attack linked to the HP the less the
    /// target has. A null target leaves the power unchanged for the link to the target.
    /// </summary>
    public double GetPower(Creature? attacker, Creature? target, bool isPvP, bool isPvE)
    {
        if (attacker is null)
        {
            return GetPower(isPvP, isPvE);
        }

        if (HasEffectType(EffectType.DeathLink))
        {
            return GetPower(isPvP, isPvE) * (-((attacker.CurrentHp * 2) / attacker.MaxHp) + 2);
        }

        if (HasEffectType(EffectType.PhysicalAttackHpLink) && target is not null)
        {
            return GetPower(isPvP, isPvE) * (-((target.CurrentHp * 2) / target.MaxHp) + 2);
        }

        return GetPower(isPvP, isPvE);
    }

    /// <summary>The abnormal time with the duration override of <c>Player.ini</c>, when the override is set.</summary>
    /// <remarks>A level from 100 to 139 adds the override to the datapack's time, and any other level replaces the time with the override.</remarks>
    private int AbnormalTimeFrom(int datapackTime)
    {
        if (!_settings.DurationOverrides.TryGetValue(Id, out var overrideTime) || OperateType == SkillOperateType.T)
        {
            return datapackTime;
        }

        if (Level is < ModifyDurationFromLevel or > ModifyDurationToLevel)
        {
            return overrideTime;
        }

        return Level < ModifyDurationToLevel ? datapackTime + overrideTime : datapackTime;
    }

    private static EffectScope? PvpOrPveScope(Creature effector, Creature effected) => effector is Playable && effected is Attackable ? EffectScope.Pve
        : effector is Playable && effected is Playable ? EffectScope.Pvp : null;

    private static (int Low, int High) ParseAffectLimit(string? text)
    {
        if (text is null)
        {
            return (0, 0);
        }

        var parts = text.Split('-');
        if (parts.Length != 2 || !int.TryParse(parts[0], out var low) || !int.TryParse(parts[1], out var high))
        {
            throw new InvalidDataException($"affectLimit '{text}' is not of the form percent-percent.");
        }

        return (low, high);
    }

    private static BaseStat? ParseBasicProperty(string? text) =>
        text is null or "NONE" ? null : BaseStatNames.Datapack.Parse(text);

    private Dictionary<EffectScope, IReadOnlyList<Effect>> CreateEffects()
    {
        var created = new Dictionary<EffectScope, IReadOnlyList<Effect>>();
        foreach (var (scope, templates) in _template.Effects)
        {
            created[scope] = templates.Select(template => _effectFactory.Create(template)).ToList();
        }

        return created;
    }

    /// <summary>
    /// The objects the skill reaches when the caster uses it: the reference's Skill.getTargetList, through the handler of the target type. A target type
    /// with no handler reaches nothing. <paramref name="target"/> is the creature the caster targets, and <paramref name="groundPoint"/> the point a
    /// ground skill is cast at.
    /// </summary>
    public IReadOnlyList<WorldObject> GetTargetList(Creature caster, bool onlyFirst, Creature? target, Location? groundPoint = null)
    {
        var handler = TargetHandlers.Find(TargetType);
        if (handler is null)
        {
            return [];
        }

        return handler.GetTargetList(new SkillTargetRequest(this, caster, onlyFirst, target, groundPoint));
    }

    /// <summary>
    /// The number of targets an area may hold. The datapack gives a range, and the reference draws a number in it at random for each use; zero is no
    /// limit.
    /// </summary>
    public int RollAffectLimit() => AffectLimit.Low + Rnd.Get(AffectLimit.High);

    public override string ToString() => $"Skill {Id} level {Level} ({Name})";
}
