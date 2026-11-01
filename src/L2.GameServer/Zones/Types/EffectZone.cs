#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/zone/type/EffectZone.java (the skills that a zone gives to the characters inside, each run with its chance, and the altered and danger flags of a character) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using L2.Commons.Util;
using L2.GameServer.Actors;
using L2.GameServer.Skills;

namespace L2.GameServer.Zones;

/// <summary>
/// A zone that gives skills to the characters inside it. Every run, each character that the chance allows is given each skill it does not have yet, when
/// the skill's conditions hold, unless the zone bypasses them. A character inside holds the altered flag, and the danger flag when the zone shows it.
/// Skills are given by the port's skill table, so a skill whose effect is not ported yet stops the run, and the zone logs it.
/// </summary>
public sealed class EffectZone : ZoneType
{
    private readonly ZoneTimer _timer = new(initialDelayMilliseconds: 0, reuseMilliseconds: 30000);
    private readonly Dictionary<int, int> _skills = [];
    private bool _hasSkillList;

    public EffectZone(int id, ZoneForm form)
        : base(id, form)
    {
        SetTarget(ZoneTarget.Playable);
    }

    /// <summary>The chance, in percent, that a character is given the skills at a run, from <c>chance</c>.</summary>
    public int Chance { get; private set; } = 100;

    /// <summary>Whether the skills are given whatever their conditions say, from <c>bypassSkillConditions</c>.</summary>
    public bool BypassConditions { get; private set; }

    /// <summary>Whether a character in the zone holds the danger flag, from <c>showDangerIcon</c>.</summary>
    public bool ShowDangerIcon { get; private set; } = true;

    /// <summary>Whether the skills are taken off a character when it leaves the zone, from <c>removeEffectsOnExit</c>.</summary>
    public bool RemoveEffectsOnExit { get; private set; }

    /// <summary>The skills the zone gives, as their id and level.</summary>
    public IReadOnlyDictionary<int, int> Skills => _skills;

    public override bool SetParameter(string name, string value)
    {
        switch (name)
        {
            case "chance":
                Chance = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            case "initialDelay":
                _timer.InitialDelayMilliseconds = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            case "reuse":
                _timer.ReuseMilliseconds = int.Parse(value, CultureInfo.InvariantCulture);
                return true;
            case "bypassSkillConditions":
                BypassConditions = bool.Parse(value);
                return true;
            case "maxDynamicSkillCount":
                _hasSkillList = true;
                return true;
            case "showDangerIcon":
                ShowDangerIcon = bool.Parse(value);
                return true;
            case "skillIdLvl":
                _hasSkillList = true;
                ReadSkills(value);
                return true;
            case "removeEffectsOnExit":
                RemoveEffectsOnExit = bool.Parse(value);
                return true;
            default:
                return base.SetParameter(name, value);
        }
    }

    protected override void OnEnter(Creature creature)
    {
        if (_hasSkillList && _timer.Start(creature.Registry.Clock.GameTicks))
        {
            creature.Registry.ZoneTasks.Activate(this);
        }

        if (creature is not Player)
        {
            return;
        }

        creature.SetInsideZone(ZoneId.Altered, true);
        if (ShowDangerIcon)
        {
            creature.SetInsideZone(ZoneId.DangerArea, true);
        }
    }

    protected override void OnExit(Creature creature)
    {
        if (creature is Player)
        {
            creature.SetInsideZone(ZoneId.Altered, false);
            if (ShowDangerIcon)
            {
                creature.SetInsideZone(ZoneId.DangerArea, false);
            }
        }

        if (!RemoveEffectsOnExit || !_hasSkillList)
        {
            return;
        }

        foreach (var (skillId, level) in _skills)
        {
            var skill = creature.Registry.SkillTable.Find(skillId, level);
            if (skill is not null && creature.Effects.IsAffectedBySkill(skill.Id))
            {
                creature.Effects.StopSkillEffects(SkillFinishType.Removed, skill.Id);
            }
        }
    }

    internal override bool RunTimer(int tick)
    {
        if (CharactersInside.Count == 0)
        {
            _timer.Stop();
            return false;
        }

        if (!Enabled || !_timer.TakeDue(tick))
        {
            return true;
        }

        foreach (var creature in CharactersInside)
        {
            if (creature is not Player || creature.IsDead || Rnd.Get(100) >= Chance)
            {
                continue;
            }

            foreach (var (skillId, level) in _skills)
            {
                var skill = creature.Registry.SkillTable.Find(skillId, level);
                if (skill is null || (!BypassConditions && !skill.CheckConditions(creature, creature)))
                {
                    continue;
                }

                if (!creature.Effects.IsAffectedBySkill(skill.Id))
                {
                    skill.ApplyEffects(creature, creature, instant: true, abnormalTime: 0);
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Reads the skills of the zone from <c>skillIdLvl</c>, which the data writes as <c>id-level</c> pairs separated by semicolons. A pair that does not read
    /// is left out.
    /// </summary>
    private void ReadSkills(string value)
    {
        foreach (var pair in value.Split(';'))
        {
            var parts = pair.Split('-');
            if (parts.Length == 2 && int.TryParse(parts[0], out var skillId) && int.TryParse(parts[1], out var level))
            {
                _skills[skillId] = level;
            }
        }
    }
}
