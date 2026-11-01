#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/holders/creature/EffectList.java (the effects of one creature: the lists by kind, the stacking by abnormal type, the limits, the removal and the flags) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Skills;
using L2.GameServer.Time;

namespace L2.GameServer.Effects;

/// <summary>
/// The effects of one creature. The buffs, the triggered buffs, the dances, the toggles, the debuffs and the passives are kept in separate lists, each in the
/// order it was added. Buffs stack by abnormal type, not by skill: a new effect replaces the one of its type only when its abnormal level is not lower, and a
/// weaker one is dropped without a trace. A herb of the same type stays on the list, not in use. The buffs are limited by the creature's maximum buff count,
/// the dances and the triggered buffs by their own limits, and the oldest go first.
/// </summary>
/// <remarks>
/// The reference keeps the list in one lock-free queue per kind and updates the icons and the packets after each change. The port keeps the lists under one
/// lock, which is re-entrant, so an effect's exit may change the list it is leaving. The packets and the icons come with the packet layer, and the short
/// buff of the reference, which only shows a buff in the short list, is not ported.
/// </remarks>
public sealed class EffectList
{
    private readonly object _gate = new();
    private readonly Creature _owner;
    private readonly List<BuffInfo> _buffs = [];
    private readonly List<BuffInfo> _triggered = [];
    private readonly List<BuffInfo> _dances = [];
    private readonly List<BuffInfo> _toggles = [];
    private readonly List<BuffInfo> _debuffs = [];
    private readonly List<BuffInfo> _passives = [];
    private readonly Dictionary<AbnormalType, BuffInfo> _stackedEffects = [];
    private readonly HashSet<AbnormalType> _blockedAbnormalTypes = [];
    private int _hiddenBuffs;
    private int _flagMask;
    private bool _queued;

    /// <summary>Makes the effect list of a creature. The list is empty and registers with the effect task only when a timed buff joins it.</summary>
    public EffectList(Creature owner)
    {
        _owner = owner;
    }

    /// <summary>Every effect that is not a passive: the buffs, the triggered buffs, the dances, the toggles and the debuffs, in that order.</summary>
    public IReadOnlyList<BuffInfo> Effects
    {
        get
        {
            lock (_gate)
            {
                return [.. _buffs, .. _triggered, .. _dances, .. _toggles, .. _debuffs];
            }
        }
    }

    /// <summary>The buffs, in the order they were added. A cancel or a steal reads them.</summary>
    public IReadOnlyList<BuffInfo> Buffs
    {
        get
        {
            lock (_gate)
            {
                return [.. _buffs];
            }
        }
    }

    /// <summary>The triggered buffs, in the order they were added. A cancel or a steal reads them with the buffs.</summary>
    public IReadOnlyList<BuffInfo> TriggeredBuffs
    {
        get
        {
            lock (_gate)
            {
                return [.. _triggered];
            }
        }
    }

    /// <summary>The dances, in the order they were added. A cancel or a steal reads them with the buffs.</summary>
    public IReadOnlyList<BuffInfo> Dances
    {
        get
        {
            lock (_gate)
            {
                return [.. _dances];
            }
        }
    }

    /// <summary>The debuffs, in the order they were added. A cancel or a steal of the debuff slot reads them.</summary>
    public IReadOnlyList<BuffInfo> Debuffs
    {
        get
        {
            lock (_gate)
            {
                return [.. _debuffs];
            }
        }
    }

    /// <summary>The passives. A passive is known for as long as the character knows its skill.</summary>
    public IReadOnlyList<BuffInfo> Passives
    {
        get
        {
            lock (_gate)
            {
                return [.. _passives];
            }
        }
    }

    /// <summary>Whether no effect of any kind is on the list.</summary>
    public bool IsEmpty
    {
        get
        {
            lock (_gate)
            {
                return _buffs.Count == 0 && _triggered.Count == 0 && _dances.Count == 0 && _toggles.Count == 0 && _debuffs.Count == 0 && _passives.Count == 0;
            }
        }
    }

    /// <summary>The buffs, not counting the herbs that are not in use.</summary>
    public int BuffCount
    {
        get
        {
            lock (_gate)
            {
                return _buffs.Count - _hiddenBuffs;
            }
        }
    }

    /// <summary>The dances and songs on the list.</summary>
    public int DanceCount
    {
        get
        {
            lock (_gate)
            {
                return _dances.Count;
            }
        }
    }

    /// <summary>The triggered buffs on the list.</summary>
    public int TriggeredBuffCount
    {
        get
        {
            lock (_gate)
            {
                return _triggered.Count;
            }
        }
    }

    /// <summary>The herbs that are on the list but not in use.</summary>
    public int HiddenBuffsCount
    {
        get
        {
            lock (_gate)
            {
                return _hiddenBuffs;
            }
        }
    }

    /// <summary>The abnormal types the creature cannot receive. A skill of a blocked type is refused without a trace.</summary>
    public IReadOnlySet<AbnormalType> BlockedAbnormalTypes
    {
        get
        {
            lock (_gate)
            {
                return new HashSet<AbnormalType>(_blockedAbnormalTypes);
            }
        }
    }

    /// <summary>Whether the creature is affected by an effect with the flag, which is the mask of every effect that is on the list except the passives.</summary>
    public bool IsAffected(EffectFlagKind flag)
    {
        lock (_gate)
        {
            return (_flagMask & EffectFlagMask.Of(flag)) != 0;
        }
    }

    /// <summary>Whether a buff of the skill is on the list.</summary>
    public bool IsAffectedBySkill(int skillId) => FindBySkillId(skillId) is not null;

    /// <summary>Whether a buff of the abnormal type is on the list.</summary>
    public bool IsAffectedByAbnormalType(AbnormalType type)
    {
        lock (_gate)
        {
            return _stackedEffects.ContainsKey(type);
        }
    }

    /// <summary>The first buff on the list with the skill's id, looking through the buffs, the triggered buffs, the dances, the toggles and the debuffs.</summary>
    public BuffInfo? FindBySkillId(int skillId)
    {
        lock (_gate)
        {
            return NonPassives().FirstOrDefault(info => info.Skill.Id == skillId);
        }
    }

    /// <summary>The buff that holds the abnormal type, which is the one that stacks.</summary>
    public BuffInfo? FindByAbnormalType(AbnormalType type)
    {
        lock (_gate)
        {
            return _stackedEffects.GetValueOrDefault(type);
        }
    }

    /// <summary>The first buff on the list with an effect of the type, looking through the same lists as <see cref="FindBySkillId"/>.</summary>
    public BuffInfo? FindFirstEffect(EffectType type)
    {
        lock (_gate)
        {
            return NonPassives().FirstOrDefault(info => info.Effects.Any(effect => effect.Type == type));
        }
    }

    /// <summary>Lets the creature receive no abnormal state of the type. Its buffs of that type are not removed by this call.</summary>
    public void BlockAbnormalType(AbnormalType type)
    {
        lock (_gate)
        {
            _blockedAbnormalTypes.Add(type);
        }
    }

    /// <summary>Lets the creature receive abnormal states of the type again.</summary>
    public void UnblockAbnormalType(AbnormalType type)
    {
        lock (_gate)
        {
            _blockedAbnormalTypes.Remove(type);
        }
    }

    /// <summary>
    /// Adds a buff, with the stacking, the limits and the replacement of the reference. A passive is kept apart and replaces the passive of its skill. A
    /// dead creature gets no buff, only a passive.
    /// </summary>
    /// <exception cref="NotSupportedException">A passive skill has a condition, which is evaluated from M6c on.</exception>
    public void Add(BuffInfo info)
    {
        lock (_gate)
        {
            var skill = info.Skill;
            if (_blockedAbnormalTypes.Contains(skill.AbnormalType))
            {
                return;
            }

            if (skill.IsPassive)
            {
                AddPassive(info);
                return;
            }

            if (info.Effected.IsDead)
            {
                return;
            }

            if (skill.AbnormalType == AbnormalType.None)
            {
                StopSkillEffects(SkillFinishType.Normal, skill.Id);
            }
            else if (!ReplaceStacked(info))
            {
                return;
            }

            var effects = ListOf(skill);
            if (!skill.IsDebuff && !skill.IsToggle && !skill.Is7Signs && !DoesStack(skill))
            {
                RemoveOldest(skill, effects);
            }

            effects.Add(info);
            info.InitializeEffects();
            RegisterIfTimed(info);
            ComputeEffectFlags();
        }
    }

    /// <summary>Removes a buff, ends its effects with the finish type, and updates the flags.</summary>
    public void Remove(SkillFinishType type, BuffInfo info)
    {
        lock (_gate)
        {
            StopAndRemove(type, info, ListOf(info.Skill));
            ComputeEffectFlags();
        }
    }

    /// <summary>Removes the buff of the skill's id, if one is on the list.</summary>
    public void StopSkillEffects(SkillFinishType type, int skillId)
    {
        lock (_gate)
        {
            var info = FindBySkillId(skillId);
            if (info is not null)
            {
                Remove(type, info);
            }
        }
    }

    /// <summary>Removes the buff of the skill, if one is on the list.</summary>
    public void StopSkillEffects(SkillFinishType type, Skill? skill)
    {
        if (skill is not null)
        {
            StopSkillEffects(type, skill.Id);
        }
    }

    /// <summary>Removes the buff that holds the abnormal type, and reports whether there was one.</summary>
    public bool StopSkillEffects(SkillFinishType type, AbnormalType abnormalType)
    {
        lock (_gate)
        {
            if (!_stackedEffects.Remove(abnormalType, out var old))
            {
                return false;
            }

            Remove(type, old);
            return true;
        }
    }

    /// <summary>Removes every effect, and clears the stacking. The creature has no effect afterwards.</summary>
    public void StopAllEffects()
    {
        lock (_gate)
        {
            StopAllBuffs(triggered: true);
            StopAllDances();
            StopAllToggles();
            StopAllDebuffs();
            _stackedEffects.Clear();
            ComputeEffectFlags();
        }
    }

    /// <summary>Removes every effect that does not stay through a death. The passives and the skills that stay after death are kept.</summary>
    public void StopAllEffectsExceptThoseThatLastThroughDeath()
    {
        lock (_gate)
        {
            RemoveWhere(_buffs, info => !info.Skill.StayAfterDeath);
            RemoveWhere(_triggered, info => !info.Skill.StayAfterDeath);
            RemoveWhere(_debuffs, info => !info.Skill.StayAfterDeath);
            RemoveWhere(_dances, info => !info.Skill.StayAfterDeath);
            RemoveWhere(_toggles, info => !info.Skill.StayAfterDeath);
            ComputeEffectFlags();
        }
    }

    /// <summary>Removes the buffs and, when asked, the triggered buffs.</summary>
    public void StopAllBuffs(bool triggered)
    {
        lock (_gate)
        {
            RemoveWhere(_buffs, _ => true);
            if (triggered)
            {
                RemoveWhere(_triggered, _ => true);
            }

            ComputeEffectFlags();
        }
    }

    /// <summary>Removes every toggle.</summary>
    public void StopAllToggles()
    {
        lock (_gate)
        {
            RemoveWhere(_toggles, _ => true);
            ComputeEffectFlags();
        }
    }

    /// <summary>Removes every dance and song.</summary>
    public void StopAllDances()
    {
        lock (_gate)
        {
            RemoveWhere(_dances, _ => true);
            ComputeEffectFlags();
        }
    }

    /// <summary>Removes every debuff.</summary>
    public void StopAllDebuffs()
    {
        lock (_gate)
        {
            RemoveWhere(_debuffs, _ => true);
            ComputeEffectFlags();
        }
    }

    /// <summary>Removes the effects whose skill ends on any action but a move: an attack, a cast or a use.</summary>
    public void StopEffectsOnAction()
    {
        lock (_gate)
        {
            RemoveWhere(_buffs, info => info.Skill.RemovedOnAnyActionExceptMove);
            RemoveWhere(_triggered, info => info.Skill.RemovedOnAnyActionExceptMove);
            RemoveWhere(_debuffs, info => info.Skill.RemovedOnAnyActionExceptMove);
            RemoveWhere(_dances, info => info.Skill.RemovedOnAnyActionExceptMove);
            RemoveWhere(_toggles, info => info.Skill.RemovedOnAnyActionExceptMove);
            ComputeEffectFlags();
        }
    }

    /// <summary>
    /// Removes the effects whose skill ends on damage. A creature that is asleep is not woken by the damage, so nothing is removed when <paramref name="awake"/> is false.
    /// </summary>
    public void StopEffectsOnDamage(bool awake)
    {
        if (!awake)
        {
            return;
        }

        lock (_gate)
        {
            RemoveWhere(_buffs, info => info.Skill.RemovedOnDamage);
            RemoveWhere(_triggered, info => info.Skill.RemovedOnDamage);
            RemoveWhere(_dances, info => info.Skill.RemovedOnDamage);
            RemoveWhere(_toggles, info => info.Skill.RemovedOnDamage);
            RemoveWhere(_debuffs, info => info.Skill.RemovedOnDamage);
            ComputeEffectFlags();
        }
    }

    /// <summary>Removes every buff that has an effect of the type.</summary>
    public void StopEffects(EffectType type)
    {
        lock (_gate)
        {
            RemoveWhere(_buffs, info => HasType(info, type));
            RemoveWhere(_triggered, info => HasType(info, type));
            RemoveWhere(_dances, info => HasType(info, type));
            RemoveWhere(_toggles, info => HasType(info, type));
            RemoveWhere(_debuffs, info => HasType(info, type));
            ComputeEffectFlags();
        }
    }

    /// <summary>
    /// Runs the list at the given game tick: a buff whose time has run out ends, and the timers of the others run when they are due. Returns whether a
    /// timed buff is left, and so whether the list stays registered with the effect task.
    /// </summary>
    public bool Tick(int nowTicks)
    {
        lock (_gate)
        {
            var nowMs = (long)nowTicks * GameTimeTaskManager.MillisInTick;
            foreach (var info in Everything().ToArray())
            {
                if (info.IsStopped)
                {
                    continue;
                }

                if (info.IsExpired(nowTicks))
                {
                    Remove(SkillFinishType.Normal, info);
                }
                else
                {
                    info.RunDueTimers(nowMs);
                }
            }

            var timed = Everything().Any(info => info.IsTimed);
            _queued = timed;
            return timed;
        }
    }

    /// <summary>Every buff of the list except the passives, in the order the searches go through them.</summary>
    private IEnumerable<BuffInfo> NonPassives() => [.. _buffs, .. _triggered, .. _dances, .. _toggles, .. _debuffs];

    /// <summary>Every buff of the list, the passives last.</summary>
    private IEnumerable<BuffInfo> Everything() => [.. NonPassives(), .. _passives];

    private List<BuffInfo> ListOf(Skill skill)
    {
        if (skill.IsPassive)
        {
            return _passives;
        }

        if (skill.IsDebuff)
        {
            return _debuffs;
        }

        if (skill.IsTriggeredSkill)
        {
            return _triggered;
        }

        if (skill.IsDance)
        {
            return _dances;
        }

        if (skill.IsToggle)
        {
            return _toggles;
        }

        return _buffs;
    }

    /// <summary>
    /// Takes the passive skill with the id off the character: its functions are removed and it is no longer listed. The character's penalties and the armour
    /// sets take their passives off this way, as a passive that stops applying is removed rather than finished.
    /// </summary>
    public void StopPassive(int skillId)
    {
        lock (_gate)
        {
            foreach (var old in _passives.Where(passive => passive.Skill.Id == skillId).ToArray())
            {
                old.IsInUse = false;
                old.RemoveStats();
                _passives.Remove(old);
            }
        }
    }

    private void AddPassive(BuffInfo info)
    {
        if (!info.Skill.CheckConditions(info.Effector, info.Effected))
        {
            return;
        }

        foreach (var old in _passives.Where(passive => passive.Skill.Id == info.Skill.Id).ToArray())
        {
            old.IsInUse = false;
            old.RemoveStats();
            _passives.Remove(old);
        }

        _passives.Add(info);
        info.InitializeEffects();
        RegisterIfTimed(info);
    }

    /// <summary>
    /// The stacking of an abnormal type. A buff of the type that is held is replaced when the new abnormal level is not lower, and a lower one is refused.
    /// A herb replaces a herb and is set aside behind a buff; a buff that is not a herb removes what holds the type. Returns false when the new buff is refused.
    /// </summary>
    private bool ReplaceStacked(BuffInfo info)
    {
        var skill = info.Skill;
        var type = skill.AbnormalType;
        if (!_stackedEffects.TryGetValue(type, out var stacked))
        {
            _stackedEffects[type] = info;
            return true;
        }

        if (skill.AbnormalLevel < stacked.Skill.AbnormalLevel)
        {
            return false;
        }

        if (skill.IsAbnormalInstant)
        {
            if (stacked.Skill.IsAbnormalInstant)
            {
                StopSkillEffects(SkillFinishType.Normal, type);
                stacked = _stackedEffects.GetValueOrDefault(type);
            }

            if (stacked is not null)
            {
                stacked.IsInUse = false;
                stacked.RemoveStats();
                _hiddenBuffs++;
            }
        }
        else
        {
            if (stacked.Skill.IsAbnormalInstant)
            {
                StopSkillEffects(SkillFinishType.Normal, type);
            }

            StopSkillEffects(SkillFinishType.Normal, type);
        }

        _stackedEffects[type] = info;
        return true;
    }

    /// <summary>Whether a buff of the skill's type is already on the list, so the new one stacks with it and takes no slot.</summary>
    private bool DoesStack(Skill skill)
    {
        var type = skill.AbnormalType;
        if (type == AbnormalType.None || IsEmpty)
        {
            return false;
        }

        return ListOf(skill).Any(info => info.Skill.AbnormalType == type);
    }

    /// <summary>Removes the oldest buffs of the list that make room for the new one, as far as the limit of the kind asks.</summary>
    private void RemoveOldest(Skill skill, List<BuffInfo> effects)
    {
        var buffsToRemove = -1;
        if (skill.IsDance)
        {
            buffsToRemove = _dances.Count - _owner.Registry.Skills.MaxDanceAmount;
        }
        else if (skill.IsTriggeredSkill)
        {
            buffsToRemove = _triggered.Count - _owner.Registry.Skills.MaxTriggeredBuffAmount;
        }
        else if (!skill.IsHealingPotionSkill)
        {
            buffsToRemove = (_buffs.Count - _hiddenBuffs) - _owner.MaxBuffCount;
        }

        foreach (var info in effects.ToArray())
        {
            if (buffsToRemove < 0)
            {
                break;
            }

            if (!info.IsInUse)
            {
                continue;
            }

            StopAndRemove(SkillFinishType.Removed, info, effects);
            buffsToRemove--;
        }
    }

    /// <summary>
    /// Takes a buff off its list and ends its effects. A herb that ends brings back the first herb of its type that was set aside. The end effects of the skill
    /// run only when the buff ended on its own, not when it was removed.
    /// </summary>
    private void StopAndRemove(SkillFinishType type, BuffInfo info, List<BuffInfo> buffs)
    {
        if (!buffs.Remove(info))
        {
            return;
        }

        info.StopAllEffects(type);
        if (!info.IsInUse)
        {
            _hiddenBuffs--;
        }
        else if (_stackedEffects.TryGetValue(info.Skill.AbnormalType, out var stacked) && ReferenceEquals(stacked, info))
        {
            _stackedEffects.Remove(info.Skill.AbnormalType);
        }

        if (info.Skill.IsAbnormalInstant && _buffs.Count > 0)
        {
            var hidden = _buffs.FirstOrDefault(buff => buff.Skill.AbnormalType == info.Skill.AbnormalType && !buff.IsInUse);
            if (hidden is not null)
            {
                hidden.IsInUse = true;
                hidden.AddStats();
                _stackedEffects[hidden.Skill.AbnormalType] = hidden;
                _hiddenBuffs--;
            }
        }

        if (type != SkillFinishType.Removed)
        {
            info.Skill.ApplyEffectScope(EffectScope.End, info, applyInstantEffects: true, addContinuousEffects: false);
        }
    }

    private void RemoveWhere(List<BuffInfo> list, Func<BuffInfo, bool> condition)
    {
        foreach (var info in list.ToArray())
        {
            if (condition(info))
            {
                StopAndRemove(SkillFinishType.Removed, info, list);
            }
        }
    }

    private static bool HasType(BuffInfo info, EffectType type) => info.Effects.Any(effect => effect.Type == type);

    /// <summary>The flags of the buffs, the triggered buffs, the dances, the toggles and the debuffs. The passives are not in the mask.</summary>
    private void ComputeEffectFlags()
    {
        var flags = 0;
        foreach (var info in NonPassives())
        {
            foreach (var effect in info.Effects)
            {
                flags |= effect.FlagMask;
            }
        }

        _flagMask = flags;
    }

    /// <summary>
    /// Asks the effect task to run this list. The request is queued once, and the list asks again only after the task has found it with no timer left,
    /// so the task's set of lists is changed by one thread and no lock is taken in the wrong order.
    /// </summary>
    private void RegisterIfTimed(BuffInfo info)
    {
        if (info.IsTimed && !_queued)
        {
            _queued = true;
            _owner.Registry.Effects.Enqueue(this);
        }
    }
}
