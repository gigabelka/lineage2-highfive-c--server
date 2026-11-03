#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Creature.java (the movement: moveToLocation, updatePosition, stopMove and the heading, without geodata; and the statistic getters, which read the calculators through CreatureStat) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Util;
using L2.GameServer.Combat;
using L2.GameServer.Data;
using L2.GameServer.Effects;
using L2.GameServer.Items;
using L2.GameServer.Movement;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.Time;
using L2.GameServer.World;
using L2.GameServer.Zones;

namespace L2.GameServer.Actors;

/// <summary>
/// The base of everything that can be affected by effects, fight, or move. A creature's statistics come from its <see cref="Base"/> values and its
/// calculators (<see cref="Stats"/>); its movement is a straight line at its move speed, one step per game tick, and it arrives when the distance is
/// covered.
/// </summary>
/// <remarks>
/// Without geodata there is no path-finding. The reference's branches for geodata, doors, fences, water, flying and vehicles are not ported: in this port
/// every straight line is passable, and no creature is in water. Path-finding comes with the geodata in a later step, and the movement code is written
/// so that a path can replace the straight line. A move that arrives is cleared at once; the reference keeps it until the next move, so its
/// <c>isMoving</c> stays true after arrival.
/// </remarks>
public abstract class Creature(WorldRegistry registry, int objectId, string name, CreatureBaseStats baseStats, int level)
    : WorldObject(registry, objectId, name)
{
    /// <summary>The heading unit of the client: 65536 units per turn.</summary>
    private const double HeadingPerDegree = 182.044444444;

    private const double DegreesPerRadian = 57.29577951308232;

    /// <summary>The ticks in one second, as a double for the speed arithmetic.</summary>
    private const double TicksPerSecond = GameTimeTaskManager.TicksPerSecond;

    /// <summary>The height change, in units, that stops a creature which must stay on the ground.</summary>
    private const int GroundJumpHeight = 300;

    /// <summary>The distance, in units, a creature may move before its zones are checked again, as the reference's revalidateZone uses.</summary>
    private const int ZoneRevalidateDistance = 100;

    /// <summary>The most passes of the zone check in one call, when a zone keeps moving the creature.</summary>
    private const int MaxZoneRevalidationPasses = 4;

    /// <summary>The skill whose level adds one buff slot each, from the reference's <c>CommonSkill.DIVINE_INSPIRATION</c>.</summary>
    private const int DivineInspirationSkillId = 1405;

    private readonly object _moveGate = new();
    private readonly object _statusGate = new();
    private readonly HashSet<Creature> _statusListeners = [];
    private readonly bool[] _chargedShots = new bool[Enum.GetValues<ShotType>().Length];
    private readonly Dictionary<int, Skill> _skills = [];
    private readonly int[] _zoneCounts = new int[Enum.GetValues<ZoneId>().Length];
    private readonly HashSet<ZoneType> _zonesIn = [];
    private EffectList? _effects;
    private double _currentHp;
    private MoveData? _move;
    private Location _lastZoneValidatePosition;
    private bool _revalidatingZones;
    private bool _revalidateZonesAgain;

    /// <summary>
    /// The values the creature's statistics start from: the template of a monster, or the class of a character. A character's class change replaces it, which is
    /// why the setter is open to the derived classes.
    /// </summary>
    public CreatureBaseStats Base { get; protected set; } = baseStats;

    private CreatureStats? _stats;

    /// <summary>The calculators of the creature's statistics, which the functions of its items, skills and effects change.</summary>
    public CreatureStats Stats => _stats ??= new CreatureStats(this);

    /// <summary>The effects on the creature: its buffs, its debuffs and its passives. The list is created when the first effect lands.</summary>
    public EffectList Effects => _effects ??= new EffectList(this);

    /// <summary>The level. A character's level changes; a monster's is its template's.</summary>
    public int Level { get; protected set; } = level;

    /// <summary>The level modifier of the formulas: <c>(level + 89) / 100</c>, which is 0.90 at level 1.</summary>
    public double LevelMod => (Level + 89) / 100d;

    /// <summary>The tables of the combat formulas, which the world holds.</summary>
    public CombatTables Combat => Registry.Combat;

    /// <summary>Half the width of the body. It is subtracted from the distance when the arrival is checked, and it is part of the attack range.</summary>
    public double CollisionRadius { get; set; }

    /// <summary>Whether the creature runs rather than walks. A monster walks until its AI runs it; a character's run toggle sets it.</summary>
    public bool IsRunning { get; set; }

    /// <summary>
    /// The maximum HP, MP and CP: the base of the level, through the calculator. The reference clamps them to at least 1 when the chain pulls them down,
    /// and so does <see cref="CreatureStats.Calc"/>.
    /// </summary>
    public int MaxHp => (int)Stats.Calc(Stat.MaxHp, Base.HpMax(Level), null, null);

    public int MaxMp => (int)Stats.Calc(Stat.MaxMp, Base.MpMax(Level), null, null);

    public int MaxCp => (int)Stats.Calc(Stat.MaxCp, Base.CpMax(Level), null, null);

    /// <summary>The HP, MP and CP a heal may raise the creature to: the maximum, through the recoverable function, as the reference's getMaxRecoverable reads it.</summary>
    public int MaxRecoverableHp => (int)CalcStat(Stat.MaxRecoverableHp, MaxHp, null, null);

    public int MaxRecoverableMp => (int)CalcStat(Stat.MaxRecoverableMp, MaxMp, null, null);

    public int MaxRecoverableCp => (int)CalcStat(Stat.MaxRecoverableCp, MaxCp, null, null);

    /// <summary>
    /// The current HP. A change is sent to the characters that have this creature as their target, as the reference's <c>broadcastStatusUpdate</c> sends
    /// it. The reference sends a change only when the bar would move; the port sends every change.
    /// </summary>
    public double CurrentHp
    {
        get => _currentHp;
        set
        {
            if (value == _currentHp)
            {
                return;
            }

            _currentHp = value;
            BroadcastHpStatus();
        }
    }

    public double CurrentMp { get; set; }

    public double CurrentCp { get; set; }

    /// <summary>
    /// The object the creature is aiming at: the target a character selected, or the one a skill was cast on. Null when it has none. The AI of a monster
    /// keeps its own target, which the observations read first.
    /// </summary>
    public WorldObject? Target { get; set; }

    /// <summary>Whether the creature is dead. A dead creature stays where it fell until it is revived.</summary>
    public bool IsDead { get; private set; }

    /// <summary>
    /// The creature whose damage reached this one last, as the reference's <c>getLastAttacker</c> reads its damage list. It is the killer when the last
    /// damage killed the creature, and a monster's drop is given to it when it is a character. Null before the first blow.
    /// </summary>
    public Creature? LastAttacker { get; private set; }

    /// <summary>Raised once when the creature dies. The connection of a player tells its client, and the AI reacts to it from M7 on.</summary>
    public event Action<Creature>? Died;

    /// <summary>Raised on the attacker when its physical attack damages a creature. The reference's listeners run at once for this one.</summary>
    public event Action<DamageNotice>? DamageDealt;

    /// <summary>
    /// Raised on the target when a physical attack damages it. The reference runs these listeners on another thread; the port runs them on the tick that
    /// lands the hit, which is the same tick the damage is applied on.
    /// </summary>
    public event Action<DamageNotice>? DamageReceived;

    /// <summary>Raised on the target when it avoids a physical attack.</summary>
    public event Action<AttackAvoidNotice>? AttackAvoided;

    /// <summary>Raised on the caster when it starts a skill, after the checks of the cast pass.</summary>
    public event Action<SkillUseNotice>? SkillUsed;

    /// <summary>
    /// Notifies the damage of a physical attack that this creature dealt to the target: the notice goes to the listeners of this creature, and then to those
    /// of the target, as the reference's <c>notifyDamageReceived</c> does. The damage must have been applied first.
    /// </summary>
    public void NotifyDamage(Creature target, double damage, bool critical)
    {
        var notice = new DamageNotice(this, target, damage, Skill: null, critical, DamageOverTime: false);
        DamageDealt?.Invoke(notice);
        target.DamageReceived?.Invoke(notice);
        Registry.Notices.OnDamage(notice);
    }

    /// <summary>Notifies that the target avoided an attack of this creature, to the listeners of the target.</summary>
    public void NotifyAttackAvoid(Creature target) => target.AttackAvoided?.Invoke(new AttackAvoidNotice(this, target, DamageOverTime: false));

    /// <summary>Notifies that this creature starts a skill against the target, to its own listeners.</summary>
    public void NotifySkillUse(Skill skill, Creature? target) => SkillUsed?.Invoke(new SkillUseNotice(this, skill, target));

    /// <summary>
    /// Adds a creature that is shown this creature's HP: the character that has selected it as its target, as the reference's <c>addStatusListener</c>
    /// does. A listener is taken off again with <see cref="RemoveStatusListener"/>.
    /// </summary>
    internal void AddStatusListener(Creature listener)
    {
        lock (_statusGate)
        {
            _statusListeners.Add(listener);
        }
    }

    /// <summary>Takes a creature off the list of those shown this creature's HP.</summary>
    internal void RemoveStatusListener(Creature listener)
    {
        lock (_statusGate)
        {
            _statusListeners.Remove(listener);
        }
    }

    /// <summary>Sends the HP of this creature to each of its status listeners that is a character with a client.</summary>
    private void BroadcastHpStatus()
    {
        Creature[] listeners;
        lock (_statusGate)
        {
            if (_statusListeners.Count == 0)
            {
                return;
            }

            listeners = [.. _statusListeners];
        }

        foreach (var listener in listeners)
        {
            if (listener is Player watcher)
            {
                watcher.Notifier?.SendStatus(this);
            }
        }
    }

    /// <summary>
    /// Kills the creature: its current HP is zero, it is dead, its effects that do not stay through a death end, and <see cref="Died"/> is raised, then the
    /// death is raised on the world. A creature that is dead already is not killed again.
    /// </summary>
    /// <param name="killer">The creature whose damage killed this one, or null when none is known.</param>
    public void Die(Creature? killer = null)
    {
        if (IsDead)
        {
            return;
        }

        IsDead = true;
        CurrentHp = 0;
        StopClientAutoAttack();
        Effects.StopAllEffectsExceptThoseThatLastThroughDeath();
        Died?.Invoke(this);
        Registry.Notices.OnDeath(new DeathNotice(killer, this));
    }

    /// <summary>
    /// Lowers the current HP by the damage, and kills the creature when less than half a point is left, as the reference's <c>reduceHp</c> does. A dead
    /// creature takes no further damage and its HP never goes below zero, so a corpse that a second blow reaches keeps a zero it is read with. The
    /// attacker and the skill are the source of the damage; the reference uses them for the kill messages and the reflection, which come with the packet
    /// layer and the skill of M6.
    /// </summary>
    public void ReduceCurrentHp(double damage, Creature? attacker, IFormulaSkill? skill)
    {
        if (IsDead)
        {
            return;
        }

        if (damage > 0)
        {
            CurrentHp = Math.Max(CurrentHp - damage, 0);
        }

        if (attacker is not null && !ReferenceEquals(attacker, this))
        {
            LastAttacker = attacker;
            OnAttackedBy(attacker);
        }

        if (CurrentHp < 0.5)
        {
            Die(ReferenceEquals(attacker, this) ? null : attacker);
        }
    }

    /// <summary>
    /// Called when a creature damages this one, before it dies of the damage. A monster answers its attacker here, and the reference does the same in its
    /// damage path. The base creature does nothing.
    /// </summary>
    protected virtual void OnAttackedBy(Creature attacker)
    {
    }

    /// <summary>
    /// Brings a dead creature back to life. Each vital is raised to its share of the maximum when it is below that share, as the reference's
    /// <c>doRevive</c> does, so a share of zero leaves the vital as it is. Returns false, and changes nothing, when the creature is alive.
    /// </summary>
    public bool Revive(double hpShare, double mpShare, double cpShare)
    {
        if (!IsDead)
        {
            return false;
        }

        IsDead = false;
        CurrentHp = Math.Max(CurrentHp, MaxHp * hpShare);
        CurrentMp = Math.Max(CurrentMp, MaxMp * mpShare);
        CurrentCp = Math.Max(CurrentCp, MaxCp * cpShare);
        return true;
    }

    /// <summary>The characteristic values of the creature, after its functions. Each one is read through the calculator, as the reference reads it.</summary>
    public int Strength => (int)Stats.Calc(Stat.StatStr, Base.Strength, null, null);

    public int Dexterity => (int)Stats.Calc(Stat.StatDex, Base.Dexterity, null, null);

    public int Constitution => (int)Stats.Calc(Stat.StatCon, Base.Constitution, null, null);

    public int Intelligence => (int)Stats.Calc(Stat.StatInt, Base.Intelligence, null, null);

    public int Wittiness => (int)Stats.Calc(Stat.StatWit, Base.Wittiness, null, null);

    public int Mentality => (int)Stats.Calc(Stat.StatMen, Base.Mentality, null, null);

    /// <summary>
    /// The multiplier of a characteristic at the creature's own value of it, from the table of <c>statBonus.xml</c>. A value above the table's last row
    /// reads the last row, where the reference would fail with an index error.
    /// </summary>
    public double BaseBonus(BaseStat stat)
    {
        var value = stat switch
        {
            BaseStat.Strength => Strength,
            BaseStat.Intelligence => Intelligence,
            BaseStat.Dexterity => Dexterity,
            BaseStat.Wittiness => Wittiness,
            BaseStat.Constitution => Constitution,
            BaseStat.Mentality => Mentality,
            _ => throw new ArgumentOutOfRangeException(nameof(stat), stat, null),
        };
        return Combat.StatBonus.Get(stat, Math.Clamp(value, 0, BaseStatBonus.MaxStatValue - 1));
    }

    /// <summary>
    /// The walking speed, in units per second: the base of the template, through the calculator. A base of zero or less gives 0, as the reference does.
    /// </summary>
    public double WalkSpeed => Base.WalkSpeed <= 0 ? 0 : Stats.Calc(Stat.MoveSpeed, Base.WalkSpeed, null, null);

    /// <summary>The running speed, in units per second.</summary>
    public double RunSpeed => Base.RunSpeed <= 0 ? 0 : Stats.Calc(Stat.MoveSpeed, Base.RunSpeed, null, null);

    /// <summary>The walking speed in water, in units per second. No creature is in water in this port, so it is read for completeness only.</summary>
    public double SwimWalkSpeed => Base.SwimWalkSpeed <= 0 ? 0 : Stats.Calc(Stat.MoveSpeed, Base.SwimWalkSpeed, null, null);

    /// <summary>The running speed in water, in units per second.</summary>
    public double SwimRunSpeed => Base.SwimRunSpeed <= 0 ? 0 : Stats.Calc(Stat.MoveSpeed, Base.SwimRunSpeed, null, null);

    /// <summary>
    /// The multiplier an administrator gave the creature with <c>//gmspeed</c>. It is applied on top of the statistics, as the reference's GM speed multiplier
    /// is, and is one for every creature an administrator did not touch.
    /// </summary>
    public double GmSpeedMultiplier { get; set; } = 1;

    /// <summary>The speed the creature moves at now: its run speed when it runs, its walk speed otherwise, times the GM speed multiplier. Units per second.</summary>
    public double MoveSpeed => (IsRunning ? RunSpeed : WalkSpeed) * GmSpeedMultiplier;

    /// <summary>The physical attack. The raid multiplier is applied to the base, and the calculator's value is capped by <c>MaxPAtk</c>.</summary>
    public double PAtk(Creature? target)
    {
        var bonus = IsRaid ? Combat.Rules.RaidPAttackMultiplier : 1.0;
        return Math.Min(CalcStat(Stat.PowerAttack, Base.PAtk * bonus, target, null), Combat.Rules.MaxPAtk);
    }

    /// <summary>
    /// The physical defence. A character takes the class multiplier of its own class against a character, and the monster one against anything else; the
    /// raid multiplier applies to a raid's base.
    /// </summary>
    public double PDef(Creature? target)
    {
        var defence = IsRaid ? Base.PDef * Combat.Rules.RaidPDefenceMultiplier : Base.PDef;
        if (target is null || this is not Playable)
        {
            return CalcStat(Stat.PowerDefence, defence, target, null);
        }

        var key = target is Playable ? ClassBalanceKey.PvpPhysicalAttackDefenceMultipliers : ClassBalanceKey.PvePhysicalAttackDefenceMultipliers;
        var multiplier = BalanceClassId is { } classId ? Combat.ClassBalance.Multiplier(key, classId) : 1f;
        return multiplier * CalcStat(Stat.PowerDefence, defence, target, null);
    }

    /// <summary>The magical attack. The raid multiplier is applied to the base, and the calculator's value is capped by <c>MaxMAtk</c>.</summary>
    public double MAtk(Creature? target, IFormulaSkill? skill)
    {
        var bonus = IsRaid ? Combat.Rules.RaidMAttackMultiplier : 1.0;
        return Math.Min(CalcStat(Stat.MagicAttack, Base.MAtk * bonus, target, skill), Combat.Rules.MaxMAtk);
    }

    /// <summary>
    /// The magical defence. A raid's base has its multiplier; when a character is attacked with a skill, the class multiplier of the <paramref name="target"/>
    /// (the attacker, from this creature's point of view) applies.
    /// </summary>
    public double MDef(Creature? target, IFormulaSkill? skill)
    {
        var defence = Base.MDef;
        if (IsRaid)
        {
            defence *= Combat.Rules.RaidMDefenceMultiplier;
        }

        if (skill is not null && target is Playable)
        {
            var key = skill.IsMagic ? ClassBalanceKey.PveMagicalSkillDefenceMultipliers : ClassBalanceKey.PvePhysicalSkillDefenceMultipliers;
            defence *= BalanceOf(key, target);
        }

        return CalcStat(Stat.MagicDefence, defence, target, skill);
    }

    /// <summary>The critical rate on the scale of 1000, rounded half up, and capped by <c>MaxPCritRate</c>.</summary>
    public int CriticalHit(Creature? target, IFormulaSkill? skill)
    {
        var value = Math.Min(CalcStat(Stat.CriticalRate, Base.CriticalRate, target, skill), Combat.Rules.MaxPCritRate);
        return (int)(value + .5);
    }

    /// <summary>
    /// The magical critical rate. A skill of a character takes the class multiplier of the target kind, and the result is capped by
    /// <c>MaxMCritRate</c>. The value is truncated to an integer after each step, as the reference's int arithmetic does.
    /// </summary>
    public int MCriticalHit(Creature? target, IFormulaSkill? skill)
    {
        var value = (int)CalcStat(Stat.MCriticalRate, 1, target, skill) * 10;
        if (skill is not null && target is not null && this is Playable && BalanceClassId is { } classId)
        {
            var key = target is Playable
                ? ClassBalanceKey.PvpMagicalSkillCriticalChanceMultipliers
                : ClassBalanceKey.PveMagicalSkillCriticalChanceMultipliers;
            value = (int)(value * Combat.ClassBalance.Multiplier(key, classId));
        }

        return Math.Min(value, Combat.Rules.MaxMCritRate);
    }

    /// <summary>The accuracy, rounded half up to a whole number.</summary>
    public int Accuracy => (int)Geometry.JavaRound(CalcStat(Stat.AccuracyCombat, 0, null, null));

    /// <summary>The evasion against an attacker, rounded half up and capped by <c>MaxEvasion</c>.</summary>
    public int EvasionRate(Creature? target) =>
        Math.Min((int)Geometry.JavaRound(CalcStat(Stat.EvasionRate, 0, target, null)), Combat.Rules.MaxEvasion);

    /// <summary>The physical attack speed. The reference rounds it to a whole number and keeps it as a double.</summary>
    public double PAtkSpd => Geometry.JavaRound(CalcStat(Stat.PowerAttackSpeed, Base.PAtkSpd, null, null));

    /// <summary>The magical attack speed, capped by <c>MaxMAtkSpeed</c>, truncated to an integer.</summary>
    public int MAtkSpd => (int)Math.Min(CalcStat(Stat.MagicAttackSpeed, Base.MAtkSpd, null, null), Combat.Rules.MaxMAtkSpeed);

    /// <summary>The shield defence: the block value of the shield the creature has.</summary>
    public int ShldDef => (int)CalcStat(Stat.ShieldDefence, 0, null, null);

    /// <summary>The value of a statistic through its calculator, from the given initial value and against the given creature and skill.</summary>
    public double CalcStat(Stat stat, double init, Creature? target, IFormulaSkill? skill) => Stats.Calc(stat, init, target, skill);

    /// <summary>
    /// The random part of a damage, as a multiplier near 1. A creature with a weapon takes the weapon's random damage; one without takes the level's
    /// (<c>5 + sqrt(level)</c>). The value is drawn from both sides of the range, in per cent.
    /// </summary>
    public double RandomDamageMultiplier()
    {
        var random = HasActiveWeapon ? (int)CalcStat(Stat.RandomDamage, 0, null, null) : 5 + (int)Math.Sqrt(Level);
        return 1 + (double)Rnd.Get(0 - random, random) / 100;
    }

    /// <summary>The element of the creature's attack: the element with the highest power, or -2 when every power is zero, as the reference returns.</summary>
    public virtual int AttackElement
    {
        get
        {
            var best = -2;
            var bestPower = 0;
            for (var element = Elements.Fire; element <= Elements.Dark; element++)
            {
                var power = (int)CalcStat(PowerStat(element), Base.ElementPower(element), null, null);
                if (power > bestPower)
                {
                    best = element;
                    bestPower = power;
                }
            }

            return best;
        }
    }

    /// <summary>The power of an element for an attack. An element outside the six gives 0.</summary>
    public virtual int AttackElementValue(int element) =>
        element is >= Elements.Fire and <= Elements.Dark ? (int)CalcStat(PowerStat(element), Base.ElementPower(element), null, null) : 0;

    /// <summary>The resistance of an element for a defence. An element outside the six gives 0.</summary>
    public virtual int DefenseElementValue(int element) =>
        element is >= Elements.Fire and <= Elements.Dark ? (int)CalcStat(ResistanceStat(element), Base.ElementResistance(element), null, null) : 0;

    /// <summary>The class of the creature's attack. A weapon in hand gives the weapon's class, which the items of M9a provide; without one, the base.</summary>
    public virtual WeaponType AttackType => Base.AttackType;

    /// <summary>Whether a weapon is in the creature's hand. Only a character can have one until the items of M9a.</summary>
    public virtual bool HasActiveWeapon => false;

    /// <summary>The item in the creature's left hand as far as a shield block cares. Only a character can wear one, from M9a.</summary>
    public virtual ShieldKind SecondaryArmor => ShieldKind.None;

    /// <summary>The character's class id for the class multipliers, or null for a creature that has none, such as a monster.</summary>
    public virtual int? BalanceClassId => null;

    /// <summary>Whether the creature is a raid boss or a grand boss. The raid multipliers apply to it.</summary>
    public virtual bool IsRaid => false;

    /// <summary>
    /// Whether a lethal strike may leave the creature at a sliver of its HP. The reference switches it off for the raid bosses and the grand bosses, and for
    /// the doors, which the port does not have.
    /// </summary>
    public bool IsLethalable => !IsRaid;

    /// <summary>Whether the creature is a servitor. Only a servitor takes the share of its master's statistics.</summary>
    public virtual bool IsServitor => false;

    /// <summary>Whether the creature is a pet. The pets come with M10b.</summary>
    public virtual bool IsPet => false;

    /// <summary>Whether the creature is a summon: a servitor or a pet.</summary>
    public bool IsSummon => this is Summon;

    /// <summary>Whether the creature is channelling a skill. The reference's channelled skills come with M6a, so no creature channels yet.</summary>
    public virtual bool IsChanneling => false;

    /// <summary>The cast the creature is making: the skill, and the tick it lands at. It is null when the creature casts nothing.</summary>
    public SkillCast? Cast { get; internal set; }

    /// <summary>Whether the creature is casting a skill now: a cast has started and has neither landed nor been broken.</summary>
    public bool IsCastingNow => Cast is not null;

    /// <summary>Whether a damage can still break the cast: the game tick has not reached the tick from which the cast is protected, as the reference's cast interrupt time says.</summary>
    public bool CanAbortCast => Cast is not null && Registry.Clock.GameTicks < Cast.InterruptTick;

    /// <summary>Whether the creature is attacking now: its attack has not ended yet, as the reference's attack end time says.</summary>
    public bool IsAttackingNow => Registry.Clock.GameTicks < Attacks.AttackEndTick;

    /// <summary>The attack state: when the attack ends, when the bow is ready, when the stance ends, the hit that is pending and whether the automatic attack is shown.</summary>
    public AttackState Attacks { get; } = new();

    /// <summary>
    /// Starts the automatic attack of the creature, as the reference's <c>clientStartAutoAttack</c> does: the first time, the creature's own client, when
    /// it is a character, and the characters that see it are sent <c>AutoAttackStart</c>. A creature that is not in the world sets the flag and sends
    /// nothing, as the reference keeps the flag apart from what its broadcast can reach.
    /// </summary>
    public void StartClientAutoAttack()
    {
        if (Attacks.AutoAttacking)
        {
            return;
        }

        Attacks.AutoAttacking = true;
        if (IsSpawned)
        {
            WorldVisibility.BroadcastAutoAttackStart(this);
        }
    }

    /// <summary>
    /// Stops the automatic attack of the creature, as the reference's <c>clientStopAutoAttack</c> does, and tells the characters that see it with
    /// <c>AutoAttackStop</c> once. A creature that has left the world is not told.
    /// </summary>
    public void StopClientAutoAttack()
    {
        if (!Attacks.AutoAttacking)
        {
            return;
        }

        Attacks.AutoAttacking = false;
        if (IsSpawned)
        {
            WorldVisibility.BroadcastAutoAttackStop(this);
        }
    }

    /// <summary>
    /// A skill's reuse delay: the skill, the delay it was started with, and the tick at which it ends. The skill and the total are kept for the client's
    /// cooldown list, which names each skill and shows how much of the delay is left.
    /// </summary>
    /// <param name="SkillId">The skill's id.</param>
    /// <param name="SkillLevel">The skill's level.</param>
    /// <param name="TotalMilliseconds">The delay the skill was started with, as the client shows the whole of it.</param>
    /// <param name="EndTick">The game tick at which the delay ends.</param>
    public readonly record struct SkillReuse(int SkillId, int SkillLevel, int TotalMilliseconds, int EndTick);

    /// <summary>The reuse delay of each skill, by the skill's reuse key. A skill with no entry, or with an entry in the past, is ready.</summary>
    private readonly Dictionary<int, SkillReuse> _reuses = [];

    /// <summary>Whether the skill is still in its reuse delay, so the creature cannot cast it yet.</summary>
    public bool IsSkillDisabled(Skill skill) => _reuses.TryGetValue(skill.ReuseKey, out var reuse) && Registry.Clock.GameTicks < reuse.EndTick;

    /// <summary>
    /// Starts the reuse delay of a skill, in milliseconds. The delay ends on the game tick that many milliseconds later, rounded down to a whole tick, as the
    /// reference's timestamps are read.
    /// </summary>
    public void DisableSkill(Skill skill, int reuseMilliseconds) =>
        _reuses[skill.ReuseKey] = new SkillReuse(
            skill.Id,
            skill.Level,
            reuseMilliseconds,
            Registry.Clock.GameTicks + (reuseMilliseconds / GameTimeTaskManager.MillisInTick));

    /// <summary>The milliseconds left in the reuse delay of a skill, or zero when it is ready.</summary>
    public int SkillRemainingReuseMs(Skill skill) =>
        _reuses.TryGetValue(skill.ReuseKey, out var reuse)
            ? Math.Max(0, (reuse.EndTick - Registry.Clock.GameTicks) * GameTimeTaskManager.MillisInTick)
            : 0;

    /// <summary>The reuse delays that have not ended, each with the milliseconds left, as the client's cooldown list shows them.</summary>
    public IReadOnlyList<(SkillReuse Reuse, int RemainingMilliseconds)> ActiveSkillReuses()
    {
        var ticks = Registry.Clock.GameTicks;
        return _reuses.Values
            .Where(reuse => ticks < reuse.EndTick)
            .Select(reuse => (reuse, (reuse.EndTick - ticks) * GameTimeTaskManager.MillisInTick))
            .ToList();
    }

    /// <summary>Clears every reuse delay, so that every skill is ready. A bridge episode starts from this state.</summary>
    public void ResetSkillReuse() => _reuses.Clear();

    /// <summary>The MP a cast of the skill takes at its start: the reference's getMpInitialConsume, through the MP consumption function.</summary>
    public int MpInitialConsumeOf(Skill skill) => (int)CalcStat(Stat.MpConsume, skill.MpInitialConsume, null, skill);

    /// <summary>
    /// The MP a skill costs this creature: the reference's getMpConsume, through the MP consumption function and the rate of the kind of the skill. The
    /// extra cost of each dance the creature holds is not ported; the shipped configuration does not turn it on.
    /// </summary>
    public int MpConsumeOf(Skill skill)
    {
        var mpConsume = CalcStat(Stat.MpConsume, skill.MpConsume, null, skill);
        if (skill.IsDance)
        {
            return (int)CalcStat(Stat.DanceMpConsumeRate, mpConsume, null, null);
        }

        if (skill.IsMagic)
        {
            return (int)CalcStat(Stat.MagicalMpConsumeRate, mpConsume, null, null);
        }

        return (int)CalcStat(Stat.PhysicalMpConsumeRate, mpConsume, null, null);
    }

    /// <summary>Spends MP. The MP is clamped at zero, as the reference clamps it.</summary>
    public void ReduceCurrentMp(double amount) => CurrentMp = Math.Max(0, CurrentMp - amount);

    /// <summary>
    /// Breaks the cast when a damage hits the creature. Only a magic or a static skill can be broken, and only while the cast can still be interrupted, as the
    /// reference's breakCast reads it.
    /// </summary>
    public void BreakCast()
    {
        if (Cast is { } cast && CanAbortCast && (cast.Skill.IsMagic || cast.Skill.IsStatic))
        {
            AbortCast();
        }
    }

    /// <summary>Aborts the cast: the skill does not land, and the creature is free to act. The reference's abortCast.</summary>
    public void AbortCast() => Cast = null;

    /// <summary>Breaks the attack when a damage hits the creature, as the reference's breakAttack does: the pending hit is dropped, if the creature is attacking.</summary>
    public void BreakAttack()
    {
        if (IsAttackingNow)
        {
            AbortAttack();
        }
    }

    /// <summary>Aborts the attack: its hit is dropped, and the creature may attack again at once.</summary>
    public void AbortAttack()
    {
        Attacks.Hit = null;
        Attacks.AttackEndTick = 0;
    }

    /// <summary>
    /// Stops what a paralysed creature does: its attack and its cast are aborted, and its movement stops, as the reference's startParalyze does. The reference
    /// also wakes the AI, which comes with M7.
    /// </summary>
    public void StartParalyze()
    {
        AbortAttack();
        AbortCast();
        StopMove();
    }

    /// <summary>The ammunition of a bow or a crossbow. Only a character can carry arrows, from M9a; a creature with none cannot shoot.</summary>
    public virtual IAmmunition? Ammunition => null;

    /// <summary>
    /// The range of a physical attack, in units. With no weapon in hand it is the template's range; with a weapon it is the weapon's range, which the items
    /// of M9a give through the calculator.
    /// </summary>
    public int PhysicalAttackRange => (int)CalcStat(Stat.PowerAttackRange, HasActiveWeapon ? 0 : Base.AtkRange, null, null);

    /// <summary>Whether the creature cannot be hurt: an effect with the invulnerability flag is on it.</summary>
    public virtual bool IsInvul => Effects.IsAffected(EffectFlagKind.Invul);

    /// <summary>Whether a buff holds the creature in place: the immobilised state, which the Immobile Buff sets and ends, as the reference's setImmobilized does.</summary>
    public bool IsImmobilized { get; set; }

    /// <summary>
    /// Whether the creature cannot move: it is dead, immobilised, stunned, rooted, asleep or paralysed. The reference's check also covers the overload and
    /// the teleport, which the port does not have.
    /// </summary>
    public bool IsMovementDisabled => IsDead || IsImmobilized || Effects.IsAffected(EffectFlagKind.Stunned) || Effects.IsAffected(EffectFlagKind.Rooted)
        || Effects.IsAffected(EffectFlagKind.Sleep) || Effects.IsAffected(EffectFlagKind.Paralyzed);

    /// <summary>Whether the creature cannot be resurrected: an effect with the resurrection-block flag is on it.</summary>
    public bool IsResurrectionBlocked => Effects.IsAffected(EffectFlagKind.BlockResurrection);

    /// <summary>
    /// The buffs the creature can have: the configured limit, and one more for each level of Divine Inspiration it knows, as the reference's maximum buff
    /// count does.
    /// </summary>
    public int MaxBuffCount => Registry.Skills.MaxBuffAmount + SkillLevel(DivineInspirationSkillId);

    /// <summary>The level the creature knows of a skill, or 0 when it does not know it.</summary>
    public int SkillLevel(int skillId) => _skills.TryGetValue(skillId, out var skill) ? skill.Level : 0;

    /// <summary>The skill the creature knows under its id, or null when it does not know one.</summary>
    public Skill? FindSkill(int skillId) => _skills.GetValueOrDefault(skillId);

    /// <summary>Makes the creature know a skill. A level of the same skill that it knew is replaced.</summary>
    public void AddSkill(Skill skill) => _skills[skill.Id] = skill;

    /// <summary>Takes a skill away from the creature.</summary>
    public void RemoveSkill(int skillId) => _skills.Remove(skillId);

    /// <summary>The skills the creature knows, one entry per skill id, at the level it has.</summary>
    public IEnumerable<Skill> KnownSkills => _skills.Values;

    /// <summary>Whether the creature is a player.</summary>
    public bool IsPlayer => this is Player;

    /// <summary>Whether the creature is a player or a summon, which a player controls.</summary>
    public bool IsPlayable => this is Playable;

    /// <summary>Whether the creature is a monster, a raid boss, a guard or another attackable NPC.</summary>
    public bool IsAttackable => this is Attackable;

    /// <summary>Whether the creature is a non-player creature.</summary>
    public bool IsNpc => this is Npc;

    /// <summary>
    /// Whether this creature is behind <paramref name="target"/>, which is the case where the target is facing away from it. A null target is never
    /// behind.
    /// </summary>
    public bool IsBehind(Creature? target) => target is not null && AttackPosition.Back == Geometry.PositionOf(this, target);

    /// <summary>Whether this creature is in front of <paramref name="target"/>.</summary>
    public bool IsInFrontOf(Creature? target) => target is not null && AttackPosition.Front == Geometry.PositionOf(this, target);

    /// <summary>The direction from this creature to a point of the map, in degrees from 0 to 360.</summary>
    public double CalculateDirectionTo(WorldObject target) => Geometry.AngleFrom(X, Y, target.X, target.Y);

    /// <summary>Whether a shot of the kind is charged. A charged shot is spent by the next attack or spell and changes its damage.</summary>
    public bool IsChargedShot(ShotType shot) => _chargedShots[(int)shot];

    /// <summary>Charges a shot of the kind, as a soulshot or a spiritshot is put into a weapon.</summary>
    public void ChargeShot(ShotType shot) => _chargedShots[(int)shot] = true;

    /// <summary>Clears a charged shot of the kind, which the next attack or spell spends.</summary>
    public void UnchargeShot(ShotType shot) => _chargedShots[(int)shot] = false;

    /// <summary>The zones the creature is inside now. The zone manager reads it to find the zones that the creature may have left.</summary>
    internal IReadOnlyCollection<ZoneType> ZonesIn => _zonesIn;

    /// <summary>
    /// Whether the creature holds a zone flag. The peace flag is not held in a PvP instance, and the PvP flag is held in one, as the reference's
    /// isInsideZone reads them; the PvP flag is not held in a peace or a no-PvP zone.
    /// </summary>
    public bool IsInsideZone(ZoneId zone)
    {
        var pvpInstance = Registry.TryGetInstance(InstanceId, out var instance) && instance!.Pvp;
        switch (zone)
        {
            case ZoneId.Pvp:
                if (pvpInstance)
                {
                    return true;
                }

                return _zoneCounts[(int)ZoneId.Pvp] > 0 && _zoneCounts[(int)ZoneId.Peace] == 0 && _zoneCounts[(int)ZoneId.NoPvp] == 0;
            case ZoneId.Peace when pvpInstance:
                return false;
            default:
                return _zoneCounts[(int)zone] > 0;
        }
    }

    /// <summary>Counts a zone flag on or off. The flags are counted, so a zone that is left does not clear a flag another zone set.</summary>
    public void SetInsideZone(ZoneId zone, bool state)
    {
        var index = (int)zone;
        if (state)
        {
            _zoneCounts[index]++;
        }
        else if (_zoneCounts[index] > 0)
        {
            _zoneCounts[index]--;
        }
    }

    /// <summary>
    /// Whether a peace zone keeps the attacker from this creature, as the reference's isInsidePeaceZone reads it: both must be playable, neither may be in a
    /// PvP instance, and one of the two must be in a peace or a no-PvP zone. A monster is never kept from a character by a zone, which the reference
    /// leaves to its aggro rule. The karma exception of the reference is not ported, with karma.
    /// </summary>
    public bool IsInsidePeaceZone(Creature attacker)
    {
        if (this is not Playable || attacker is not Playable)
        {
            return false;
        }

        if (Registry.TryGetInstance(InstanceId, out var instance) && instance!.Pvp)
        {
            return false;
        }

        return IsInsideZone(ZoneId.Peace) || attacker.IsInsideZone(ZoneId.Peace) || IsInsideZone(ZoneId.NoPvp) || attacker.IsInsideZone(ZoneId.NoPvp);
    }

    /// <summary>
    /// Checks the zones at the creature's position, as the reference's revalidateZone does: it enters the zones it is in and leaves the others. Unless
    /// <paramref name="force"/> is set, a creature that has moved less than 100 units since the last check is not checked again.
    /// </summary>
    /// <remarks>
    /// A zone that moves the creature (a boss's lair teleports a character out) asks for another check; the check runs again until no zone asks, up to a few
    /// passes, so an entry that is refused in the same tick is still honoured.
    /// </remarks>
    public void RevalidateZone(bool force)
    {
        if (!IsSpawned)
        {
            return;
        }

        var last = _lastZoneValidatePosition;
        var dx = (double)X - last.X;
        var dy = (double)Y - last.Y;
        var dz = (double)Z - last.Z;
        if (!force && (dx * dx) + (dy * dy) + (dz * dz) < ZoneRevalidateDistance * ZoneRevalidateDistance)
        {
            return;
        }

        _lastZoneValidatePosition = Position;
        if (_revalidatingZones)
        {
            _revalidateZonesAgain = true;
            return;
        }

        _revalidatingZones = true;
        try
        {
            for (var pass = 0; pass < MaxZoneRevalidationPasses; pass++)
            {
                _revalidateZonesAgain = false;
                Registry.Zones.Revalidate(this);
                if (!_revalidateZonesAgain)
                {
                    break;
                }
            }
        }
        finally
        {
            _revalidatingZones = false;
        }
    }

    /// <summary>Records that the creature is inside a zone. The zone manager calls it when the creature enters.</summary>
    internal void EnterZone(ZoneType zone) => _zonesIn.Add(zone);

    /// <summary>Records that the creature has left a zone. The zone manager calls it when the creature leaves.</summary>
    internal void LeaveZone(ZoneType zone) => _zonesIn.Remove(zone);

    /// <summary>Takes the creature out of every zone it is in, as the reference does when a creature leaves the world.</summary>
    internal void LeaveAllZones()
    {
        foreach (var zone in _zonesIn.ToArray())
        {
            zone.RemoveCharacter(this);
        }
    }

    /// <summary>Whether the creature is moving now. A move that arrived is cleared at once.</summary>
    public bool IsMoving
    {
        get
        {
            lock (_moveGate)
            {
                return _move is not null;
            }
        }
    }

    /// <summary>Raised once when a move ends by reaching its destination. The AI reacts to it from M7 on.</summary>
    public event Action<Creature>? Arrived;

    /// <summary>Whether the creature must stay on the ground. Such a creature stops moving when its height changes by more than 300 units in one step.</summary>
    protected virtual bool IsGroundBound => false;

    /// <summary>
    /// Starts a walk to a point. The creature stops <paramref name="offset"/> units short of the point, five units more than asked, as the
    /// reference does, so that it is in range after rounding. Returns false, and changes nothing, when the creature has no speed or is
    /// already in range.
    /// </summary>
    public bool MoveToLocation(int x, int y, int z, int offset = 0)
    {
        // A creature that cannot move refuses the walk, as the reference's movement checks do before it asks for one.
        if (IsMovementDisabled)
        {
            return false;
        }

        lock (_moveGate)
        {
            var speed = MoveSpeed;
            if (speed <= 0)
            {
                return false;
            }

            var dx = (double)(x - X);
            var dy = (double)(y - Y);
            var dz = (double)(z - Z);
            var distance = Math.Sqrt((dx * dx) + (dy * dy));
            double cos;
            double sin;
            var destinationX = x;
            var destinationY = y;

            if (offset > 0 || distance < 1)
            {
                // The height difference is counted against the offset, so that the creature stops in range on another floor too.
                offset = (int)(offset - Math.Abs(dz));
                if (offset < 5)
                {
                    offset = 5;
                }

                if (distance < 1 || distance - offset <= 0)
                {
                    return false;
                }

                sin = dy / distance;
                cos = dx / distance;
                distance -= offset - 5;
                destinationX = X + (int)(distance * cos);
                destinationY = Y + (int)(distance * sin);
            }
            else
            {
                sin = dy / distance;
                cos = dx / distance;
            }

            // A straight line between two points of the map stays inside it, so checking the end point checks the walk.
            if (!WorldGeometry.IsInsideX(destinationX) || !WorldGeometry.IsInsideY(destinationY))
            {
                return false;
            }

            SetHeading(CalculateHeading(cos, sin));
            _move = new MoveData(Registry.Clock.GameTicks, destinationX, destinationY, z);
            Registry.Movement.Register(this);
            WorldVisibility.BroadcastMove(this, destinationX, destinationY, z);
            return true;
        }
    }

    /// <summary>
    /// Ends the current move where the creature is. When a location is given, the creature is put there with its heading. Nothing is
    /// reported to the AI: the caller decides what the stop means.
    /// </summary>
    public void StopMove(Location? location = null)
    {
        lock (_moveGate)
        {
            _move = null;
        }

        Registry.Movement.Unregister(this);
        if (location is { } at)
        {
            SetXyz(at.X, at.Y, at.Z);
            SetHeading(at.Heading);
        }

        WorldVisibility.BroadcastStop(this);
    }

    /// <summary>
    /// Moves the creature for one game tick. Returns true when the move has ended: the creature has arrived, its move was cleared, or it
    /// is no longer in the world. The movement task then unregisters it and raises <see cref="Arrived"/> when it arrived.
    /// </summary>
    internal bool UpdatePosition()
    {
        lock (_moveGate)
        {
            if (!IsSpawned)
            {
                _move = null;
                return true;
            }

            var move = _move;
            if (move is null)
            {
                return true;
            }

            if (!move.Started)
            {
                move.Timestamp = move.StartTime;
                move.XAccurate = X;
                move.YAccurate = Y;
                move.Started = true;
            }

            var ticks = Registry.Clock.GameTicks;
            if (move.Timestamp == ticks)
            {
                return false;
            }

            var previousZ = Z;
            var dx = move.DestinationX - move.XAccurate;
            var dy = move.DestinationY - move.YAccurate;
            var dz = move.DestinationZ - previousZ;

            // The horizontal distance is used alone when the creature is close and the height gap is only a step: the client's
            // height is not the server's, and a step must not stall the walk.
            var delta = (dx * dx) + (dy * dy);
            if (delta < 10000 && dz * dz > 2500)
            {
                delta = Math.Sqrt(delta);
            }
            else
            {
                delta = Math.Sqrt(delta + (dz * dz));
            }

            delta = Math.Max(0.00001, delta - CollisionRadius);
            var distFraction = double.MaxValue;
            if (delta > 1)
            {
                var distPassed = MoveSpeed * (ticks - move.Timestamp) / TicksPerSecond;
                distFraction = distPassed / delta;
            }

            if (distFraction > 1)
            {
                SetXyz(move.DestinationX, move.DestinationY, move.DestinationZ);
                _move = null;
                return true;
            }

            var newZ = previousZ + (int)((dz * distFraction) + 0.5);
            move.XAccurate += dx * distFraction;
            move.YAccurate += dy * distFraction;
            if (IsGroundBound && Math.Abs(newZ - previousZ) > GroundJumpHeight)
            {
                // The reference sends the creature back to its spawn here; spawns come in M7.
                _move = null;
                return true;
            }

            SetXyz((int)move.XAccurate, (int)move.YAccurate, newZ);
            move.Timestamp = ticks;
            return false;
        }
    }

    internal void RaiseArrived() => Arrived?.Invoke(this);

    /// <summary>The class multiplier of the creature's kind, for the formulas that read it.</summary>
    private double BalanceOf(ClassBalanceKey key, Creature creature) =>
        creature.BalanceClassId is { } classId ? Combat.ClassBalance.Multiplier(key, classId) : 1f;

    /// <summary>The statistic of the power of an element.</summary>
    private static Stat PowerStat(int element) => element switch
    {
        Elements.Fire => Stat.FirePower,
        Elements.Water => Stat.WaterPower,
        Elements.Wind => Stat.WindPower,
        Elements.Earth => Stat.EarthPower,
        Elements.Holy => Stat.HolyPower,
        _ => Stat.DarkPower,
    };

    /// <summary>The statistic of the resistance to an element.</summary>
    private static Stat ResistanceStat(int element) => element switch
    {
        Elements.Fire => Stat.FireRes,
        Elements.Water => Stat.WaterRes,
        Elements.Wind => Stat.WindRes,
        Elements.Earth => Stat.EarthRes,
        Elements.Holy => Stat.HolyRes,
        _ => Stat.DarkRes,
    };

    /// <summary>The heading of a direction, in the client's units. It is the reference's <c>calculateHeadingFrom</c>.</summary>
    private static int CalculateHeading(double cos, double sin)
    {
        var angle = Math.Atan2(sin, cos) * DegreesPerRadian;
        if (angle < 0)
        {
            angle += 360;
        }

        return (int)(angle * HeadingPerDegree);
    }
}
