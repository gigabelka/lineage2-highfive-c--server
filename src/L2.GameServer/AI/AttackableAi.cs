#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/ai/AttackableAI.java (the thinking of a monster: its aggro on what it sees, its target among the most hated, its chase and its blows, its clan's help, its return to the spawn when the fight times out or it drifts too far, and the offensive skill it picks) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Util;
using L2.Commons.Xml;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Skills;
using L2.GameServer.Time;
using L2.GameServer.World;
using L2.GameServer.Zones;

namespace L2.GameServer.AI;

/// <summary>
/// The intelligence of a monster. Idle, it does nothing. Active, it adds to its hate list each character it may attack that it sees, and it attacks the
/// most hated one. Attacking, it chases the target, strikes it, and picks an offensive skill when it can. A fight that lasts two minutes, a monster that has
/// drifted too far from its spawn, or a target that is gone, send it back to its spawn.
/// </summary>
/// <remarks>
/// Not ported yet, and not needed for the sandbox's milestone: the geodata line of sight, the monsters that step aside from each other, the archers' retreat,
/// the chaos of raid bosses, the spawn's aggro distance check (off in the shipped configuration), the random walk, the leader and minion rules, the suicide
/// and the heal and resurrection skills, and the choice between a short- and a long-range skill, which is one list here. The skill's conditions and its
/// cast are the skill flow's, so a skill that is not ported yet is skipped.
/// </remarks>
public sealed class AttackableAi : CreatureAi
{
    /// <summary>The longest fight, in game ticks: two minutes, as the reference's <c>MAX_ATTACK_TIMEOUT</c>.</summary>
    private const int MaxAttackTimeoutTicks = 1200;

    /// <summary>The time after a spawn in which a clan does not answer a fight, in game ticks: seven seconds.</summary>
    private const int ClanHelpSpawnGraceTicks = 7 * GameTimeTaskManager.TicksPerSecond;

    /// <summary>The height difference beyond which a clan does not answer a fight, in units.</summary>
    private const int ClanHelpHeightLimit = 600;

    /// <summary>The range of the chance, in percent, that a monster uses a skill at a think: the reference's default bounds of the template.</summary>
    private const int MinSkillChance = 7;
    private const int MaxSkillChance = 15;

    private readonly Attackable _npc;
    private List<Skill>? _offensive;
    private int _globalAggro;
    private int _attackTimeout = int.MaxValue;

    public AttackableAi(Attackable actor)
        : base(actor)
    {
        _npc = actor;
    }

    /// <summary>
    /// The count of thinks before the monster attacks what it sees. It is negative after a spawn, and each think moves it towards zero, so a new monster
    /// waits a few seconds before it attacks.
    /// </summary>
    public int GlobalAggro => _globalAggro;

    /// <summary>Rolls the delay of a spawned monster before it attacks what it sees: four to eight thinks, as the reference's default does.</summary>
    public void RollGlobalAggro() => _globalAggro = -(Rnd.Get(5) + 4);

    /// <summary>Moves the monster to a point, for its return to the spawn.</summary>
    public void GoTo(Location point) => MoveTo(point.X, point.Y, point.Z);

    /// <summary>Asks the intelligence to watch for a target. The attack timeout is off while it watches.</summary>
    public void SetIntentionActive()
    {
        _attackTimeout = int.MaxValue;
        SetIntention(Intention.Active, null);
    }

    /// <summary>Asks the intelligence to fight the target. The fight times out two minutes after the last hit or the last decision.</summary>
    public void SetIntentionAttack(Creature target)
    {
        _attackTimeout = _npc.Registry.Clock.GameTicks + MaxAttackTimeoutTicks;
        SetIntention(Intention.Attack, target);
    }

    /// <summary>Asks the intelligence to do nothing.</summary>
    public void SetIntentionIdle() => SetIntention(Intention.Idle, null);

    /// <summary>
    /// The monster has been hit by an attacker: the fight is renewed, the attacker is on the hate list, and the monster fights it, and its clan helps, as
    /// the reference's <c>notifyActionAttacked</c> does.
    /// </summary>
    public void OnAttacked(Creature attacker)
    {
        _attackTimeout = _npc.Registry.Clock.GameTicks + MaxAttackTimeoutTicks;
        if (_globalAggro < 0)
        {
            _globalAggro = 0;
        }

        if (!_npc.IsInAggroList(attacker))
        {
            _npc.AddDamageHate(attacker, 0, 1);
        }

        _npc.IsRunning = true;
        if (Intention != Intention.Attack || _npc.GetMostHated() != Target)
        {
            SetIntentionAttack(attacker);
        }

        CallClan(attacker);
    }

    /// <summary>
    /// A creature has done something that angers the monster: it is added to the hate list with the aggro, and the monster fights it, as the reference's
    /// <c>notifyActionAggression</c> does.
    /// </summary>
    public void OnAggression(Creature target, int aggro)
    {
        if (_npc.IsDead)
        {
            return;
        }

        _npc.AddDamageHate(target, 0, aggro);
        if (Intention != Intention.Attack)
        {
            _npc.IsRunning = true;
            SetIntentionAttack(target);
        }
    }

    /// <summary>
    /// Thinks for the intention the monster has. A monster that is idle wakes when a character is in the world around it, as the reference's idle-to-active
    /// promotion does; a monster in a region that is not active does not think at all.
    /// </summary>
    public override void Think()
    {
        if (_npc.IsDead || _npc.Region?.IsActive != true)
        {
            return;
        }

        if (Intention == Intention.Idle && WorldRegistry.GetVisibleObjects<Player>(_npc).Count > 0)
        {
            SetIntentionActive();
        }

        base.Think();
    }

    /// <summary>The reference's thinkActive: the aggro on what the monster sees, and the walk back to its spawn when it has drifted too far.</summary>
    protected override void ThinkActive()
    {
        if (_globalAggro != 0)
        {
            _globalAggro += _globalAggro < 0 ? 1 : -1;
        }

        if (_globalAggro >= 0)
        {
            foreach (var target in WorldRegistry.GetVisibleObjects<Creature>(_npc))
            {
                if (IsAggressiveTowards(target) && _npc.GetHating(target) == 0)
                {
                    _npc.AddDamageHate(target, 0, 0);
                }
            }

            var hated = _npc.GetMostHated();
            if (hated is not null && _npc.GetHating(hated) + _globalAggro > 0)
            {
                _npc.IsRunning = true;
                SetIntentionAttack(hated);
                return;
            }
        }

        if (_npc.CurrentHp == _npc.MaxHp && _npc.CurrentMp == _npc.MaxMp && _npc.AttackBy.Count > 0 && Rnd.Get(500) == 0)
        {
            _npc.ClearAggroList();
            _npc.ClearAttackBy();
        }

        if (_npc.SpawnPoint is { } spawn && Distance2D(spawn) > Settings.MaxDriftRange && IsTargetGone())
        {
            _npc.IsRunning = false;
            _npc.ReturnHome();
            return;
        }

        if (Target is Player { IsDead: true })
        {
            return;
        }
    }

    /// <summary>The reference's thinkAttack, without the rules that are not ported (see the class's remarks).</summary>
    protected override void ThinkAttack()
    {
        if (_npc.IsCastingNow)
        {
            return;
        }

        var mostHate = _npc.GetMostHated();
        if (mostHate is null)
        {
            SetIntentionActive();
            return;
        }

        Target = mostHate;
        var combinedCollision = (int)(_npc.CollisionRadius + mostHate.CollisionRadius);
        if (_npc.IsMovementDisabled)
        {
            if (IsInAttackRange(mostHate, combinedCollision))
            {
                Strike(mostHate);
            }

            return;
        }

        if (mostHate.IsDead)
        {
            _npc.StopHating(mostHate);
            return;
        }

        if (_attackTimeout < _npc.Registry.Clock.GameTicks)
        {
            EndFight();
            return;
        }

        if (!_npc.IsMoving || _npc.AiParameters.Type == AiType.Mage)
        {
            if (UseSkill(mostHate))
            {
                return;
            }
        }

        var range = _npc.PhysicalAttackRange + combinedCollision;
        if (_npc.IsMoving)
        {
            range *= 2;
        }

        if (_npc.AiParameters.Type == AiType.Archer)
        {
            range = 850 + combinedCollision;
        }

        if (_npc.CalculateDistance2D(mostHate) > range)
        {
            if (CanBeChased(mostHate))
            {
                MoveToPawn(mostHate, range);
            }

            return;
        }

        Strike(mostHate);
    }

    /// <summary>The fight has lasted two minutes: the monster forgets it, and walks back to its spawn when it is in the shared world.</summary>
    private void EndFight()
    {
        SetIntentionActive();
        Target = null;
        _npc.ClearAggroList();
        _npc.ClearAttackBy();
        _npc.IsRunning = false;
        if (_npc.SpawnPoint is { } spawn && _npc.InstanceId == WorldRegistry.UniverseInstanceId)
        {
            _npc.Registry.Teleport(_npc, spawn.X, spawn.Y, spawn.Z, WorldRegistry.UniverseInstanceId);
        }
    }

    /// <summary>
    /// The reference's aggro rule for a creature. A character is seen within the monster's aggro range, and only by an aggressive monster; a guard sees
    /// only the monsters it is allowed to attack; an NPC is never seen; and a peace-zone rule, which the settings may turn off, keeps a character in a
    /// peace and no-PvP zone unseen.
    /// </summary>
    private bool IsAggressiveTowards(Creature target)
    {
        if (target.IsInvul || target.IsDead)
        {
            return false;
        }

        if (target is Playable && target.CalculateDistance3D(_npc) > _npc.AiParameters.AggroRange)
        {
            return false;
        }

        if (_npc is Guard)
        {
            return target is Monster monster && Settings.GuardAttackAggroMob && monster.AiParameters.IsAggressive;
        }

        if (target is Npc)
        {
            return false;
        }

        if (!Settings.AltMobAgroInPeaceZone && target.IsInsideZone(ZoneId.Peace) && target.IsInsideZone(ZoneId.NoPvp))
        {
            return false;
        }

        return _npc.AiParameters.IsAggressive;
    }

    /// <summary>
    /// Asks the clan of the monster to help it against the attacker: each clan member within its help range that is not fighting, is older than seven
    /// seconds and is on the same height is given the attacker. A character is given as an aggression; a monster that attacked is given as the hate it has.
    /// </summary>
    private void CallClan(Creature attacker)
    {
        if (_npc.Clans.Count == 0 || !_npc.AttackBy.Contains(attacker))
        {
            return;
        }

        var factionRange = _npc.AiParameters.ClanHelpRange + (int)_npc.CollisionRadius;
        foreach (var nearby in WorldRegistry.GetVisibleObjectsInRange<Attackable>(_npc, factionRange))
        {
            if (nearby.IsDead || Math.Abs(attacker.Z - nearby.Z) > ClanHelpHeightLimit)
            {
                continue;
            }

            if (_npc.Registry.Clock.GameTicks - nearby.SpawnTick < ClanHelpSpawnGraceTicks)
            {
                continue;
            }

            if (nearby.Ai.Intention is not (Intention.Idle or Intention.Active) || !_npc.IsInMyClan(nearby))
            {
                continue;
            }

            if (attacker is Playable)
            {
                nearby.Ai.OnAggression(attacker, 1);
            }
            else if (nearby.Ai.Intention != Intention.Attack)
            {
                nearby.AddDamageHate(attacker, 0, _npc.GetHating(attacker));
                nearby.Ai.SetIntentionAttack(attacker);
            }
        }
    }

    /// <summary>
    /// Uses an offensive skill of the template against the target, when the chance of a skill comes up and a skill is in range, affordable and ready. A
    /// skill whose effect is not ported is never chosen. Returns whether a cast started.
    /// </summary>
    private bool UseSkill(Creature target)
    {
        if (Rnd.Get(100) >= MinSkillChance + Rnd.Get(MaxSkillChance - MinSkillChance + 1))
        {
            return false;
        }

        var candidates = OffensiveSkills().Where(skill => IsReady(skill, target)).ToList();
        if (candidates.Count == 0)
        {
            return false;
        }

        var skill = candidates[Rnd.Get(candidates.Count)];
        return Cast(skill, target).Started;
    }

    /// <summary>Whether a skill can be cast at the target now: the monster is not casting it already, its cost is paid, and it is in its range.</summary>
    private bool IsReady(Skill skill, Creature target)
    {
        if (_npc.IsSkillDisabled(skill) || _npc.CurrentMp < _npc.MpConsumeOf(skill))
        {
            return false;
        }

        if (skill.CastRange >= 1 && _npc.CalculateDistance3D(target) >= skill.CastRange)
        {
            return false;
        }

        return skill.CheckConditions(_npc, target);
    }

    /// <summary>
    /// The offensive skills of the template, read once: the skills it names in its skill list, that are not passive or toggled and that harm their target,
    /// and whose effects the port has. A skill whose effects are not ported yet is left out here, so the monster never tries it.
    /// </summary>
    private List<Skill> OffensiveSkills()
    {
        if (_offensive is not null)
        {
            return _offensive;
        }

        _offensive = [];
        foreach (var element in _npc.Template.Source.Element("skillList")?.Elements("skill") ?? [])
        {
            var skill = _npc.Registry.SkillTable.Find(element.IntAttribute("id"), element.IntAttribute("level"));
            if (skill is null || skill.IsPassive || skill.IsToggle || !skill.HasNegativeEffect || !IsSupported(skill))
            {
                continue;
            }

            _offensive.Add(skill);
        }

        return _offensive;
    }

    private static bool IsSupported(Skill skill)
    {
        try
        {
            skill.EnsureEffects();
            return true;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Whether the monster may walk to the target: the target is alive and in the world.</summary>
    private static bool CanBeChased(Creature target) => !target.IsDead && target.IsSpawned;

    private bool IsInAttackRange(Creature target, int combinedCollision) =>
        _npc.CalculateDistance2D(target) <= _npc.PhysicalAttackRange + combinedCollision;

    /// <summary>Whether the target is gone for a return: none, invisible, or a dead character that the monsters do not camp.</summary>
    private bool IsTargetGone() =>
        Target is null || !Target.IsSpawned || (Target is Player { IsDead: true } && !Settings.AttackablesCampPlayerCorpses);

    private AiSettings Settings => _npc.Registry.AiSettings;

    private double Distance2D(Location point)
    {
        var dx = (double)_npc.X - point.X;
        var dy = (double)_npc.Y - point.Y;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }
}
