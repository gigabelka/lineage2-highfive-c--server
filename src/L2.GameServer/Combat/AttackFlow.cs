#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Creature.java (doAttack, doAttackHitSimple, doAttackHitByBow, onHitTimer and calculateTimeBetweenAttacks) and taskmanagers/AttackStanceTaskManager.java (the 15 second stance) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Items;
using L2.GameServer.Stats;
using L2.GameServer.Time;
using L2.GameServer.World;

namespace L2.GameServer.Combat;

/// <summary>Why an attack did not start.</summary>
public enum AttackRefusal
{
    /// <summary>The attacker or the target is dead, or the target cannot be attacked.</summary>
    Dead,

    /// <summary>The attacker is still busy with its last attack, or its bow is not ready.</summary>
    Busy,

    /// <summary>The target is beyond the attack range, which the AI checks before it attacks.</summary>
    OutOfRange,

    /// <summary>A bow attack has no ammunition to spend.</summary>
    NoAmmunition,

    /// <summary>A peace zone keeps the attacker from the target, which must be a character, as the reference's peace rule reads it.</summary>
    PeaceZone,
}

/// <summary>The result of an attack that started: the attack is decided when it starts, and its hit lands at <see cref="Hit"/>'s due tick.</summary>
public sealed record AttackStart(AttackRefusal? Refusal, PendingHit? Hit)
{
    public bool Started => Refusal is null;
}

/// <summary>
/// A hit that is decided and not yet landed. The reference decides the hit when the attack starts and applies it in a scheduled task, which is the
/// <see cref="PendingHit"/>'s due tick here.
/// </summary>
/// <param name="Target">The target of the hit.</param>
/// <param name="DamageValue">The damage, truncated to a whole number as the reference truncates it.</param>
/// <param name="Critical">Whether the hit is critical.</param>
/// <param name="Missed">Whether the attack missed.</param>
/// <param name="Shield">What the target's shield did.</param>
/// <param name="SoulShot">Whether the hit was made with a charged soulshot.</param>
/// <param name="Ranged">Whether the hit is a bow or crossbow hit.</param>
/// <param name="DueTick">The game tick at which the hit lands.</param>
public sealed record PendingHit(Creature Target, int DamageValue, bool Critical, bool Missed, ShieldDefence Shield, bool SoulShot, bool Ranged, int DueTick);

/// <summary>What a landed hit did.</summary>
/// <param name="Missed">Whether the attack missed, in which case nothing else applies.</param>
/// <param name="Damage">The damage the target took.</param>
/// <param name="Critical">Whether the hit was critical.</param>
/// <param name="Shield">What the target's shield did.</param>
/// <param name="ReflectedDamage">The damage the target reflected back to the attacker.</param>
/// <param name="Killed">Whether the target died from the hit.</param>
public sealed record AttackOutcome(bool Missed, int Damage, bool Critical, ShieldDefence Shield, int ReflectedDamage, bool Killed);

/// <summary>
/// The attack state of a creature: when its attack ends, when its bow is ready again, when its attack stance ends, and the hit it has pending. The
/// times are game ticks, of 100 ms, where the reference keeps nanoseconds; the coarser time changes when a hit lands by less than a tick.
/// </summary>
public sealed class AttackState
{
    /// <summary>The tick at which the attack ends, and the creature can attack again.</summary>
    public int AttackEndTick { get; set; }

    /// <summary>The tick at which a bow is ready again.</summary>
    public int BowDisableEndTick { get; set; }

    /// <summary>The tick at which the attack stance ends. A character is in the stance for 15 seconds after it attacks or is attacked.</summary>
    public int StanceEndTick { get; set; }

    /// <summary>The hit that has not landed yet, or null.</summary>
    public PendingHit? Hit { get; set; }

    /// <summary>
    /// Whether the characters that see the creature have been told that it is in its automatic attack. The reference keeps the same flag on its
    /// intelligence, and sends <c>AutoAttackStart</c> once and <c>AutoAttackStop</c> when the attack ends.
    /// </summary>
    public bool AutoAttacking { get; set; }
}

/// <summary>
/// The ammunition of a bow or a crossbow. The arrows are the items of M9a; a creature with no ammunition cannot shoot. A shot spends one arrow, whether or
/// not it hits, as the reference does.
/// </summary>
public interface IAmmunition
{
    /// <summary>Spends one arrow. Returns false, and spends nothing, when there is none.</summary>
    bool TryConsume();
}

/// <summary>
/// The attack of a creature on a target: the checks, the timings, the decision of the hit, and the landing of the hit. The reference's hit timer is a
/// scheduled task; the port keeps the hit as a <see cref="PendingHit"/> and lands it in <see cref="Tick"/>, which the owner of the creature calls on each
/// game tick. The owner is the <see cref="HitTaskManager"/>, which calls it for each creature that has started an attack.
/// </summary>
public static class AttackFlow
{
    /// <summary>The attack stance: 15 seconds, as the reference's stance task keeps it.</summary>
    public const int StanceTicks = 15 * GameTimeTaskManager.TicksPerSecond;

    /// <summary>
    /// Starts an attack. The refusal is returned when the attack cannot start; otherwise the hit is decided now: the attack is spent (an arrow for a bow),
    /// the soulshot is used, and the hit is pending until its tick.
    /// </summary>
    public static AttackStart Start(Creature attacker, Creature target, IFormulaSkill? skill = null)
    {
        if (attacker.IsDead || target.IsDead || target.IsInvul)
        {
            return Refused(AttackRefusal.Dead);
        }

        if (target.IsInsidePeaceZone(attacker))
        {
            return Refused(AttackRefusal.PeaceZone);
        }

        var now = attacker.Registry.Clock.GameTicks;
        var ranged = attacker.HasActiveWeapon && attacker.AttackType.IsRanged();
        if (attacker.IsAttackingNow || (ranged && attacker.Attacks.BowDisableEndTick > now))
        {
            return Refused(AttackRefusal.Busy);
        }

        if (!InRange(attacker, target))
        {
            return Refused(AttackRefusal.OutOfRange);
        }

        if (ranged && (attacker.Ammunition is not { } ammunition || !ammunition.TryConsume()))
        {
            return Refused(AttackRefusal.NoAmmunition);
        }

        // The reference's attack speed gives the time of one attack, and the hit comes halfway through it. A bow is slower: its hit comes at the end
        // of the attack, and the attack ends at the half plus the reuse.
        var timeAtk = (int)(500000 / attacker.PAtkSpd);
        var timeToHit = timeAtk / 2;
        var soulShot = attacker.IsChargedShot(ShotType.SoulShot);
        var soulShotGrade = attacker is Player shooter && shooter.Inventory.Weapon is { } weapon ? (int)weapon.Template.Grade : 0;
        var rules = attacker.Combat.Rules;
        var missed = Formulas.CalcHitMiss(attacker, target);
        var shield = ShieldDefence.Failed;
        var critical = false;
        var damage = 0;
        if (!missed)
        {
            shield = Formulas.CalcShldUse(attacker, target, skill);
            critical = Formulas.CalcCrit(attacker, target, skill);
            damage = (int)Formulas.CalcPhysDam(attacker, target, skill, shield, critical, soulShot);
            if (ranged && rules.DistanceBowDamage)
            {
                damage = (int)(damage * ((attacker.CalculateDistance3D(target) / 4000) + 0.8));
            }
        }

        var hitDelay = ranged ? timeAtk : timeToHit;
        var attackEnd = ranged ? timeToHit : timeAtk;
        var hit = new PendingHit(target, damage, critical, missed, shield, soulShot, ranged, now + ToTicks(hitDelay));
        attacker.Attacks.Hit = hit;
        attacker.Attacks.AttackEndTick = now + ToTicks(attackEnd);
        if (ranged)
        {
            attacker.Attacks.BowDisableEndTick = now + ToTicks(timeAtk);
        }

        if (soulShot)
        {
            attacker.UnchargeShot(ShotType.SoulShot);
        }

        if (attacker.IsPlayer)
        {
            attacker.Attacks.StanceEndTick = now + StanceTicks;
        }

        if (target.IsPlayer)
        {
            target.Attacks.StanceEndTick = now + StanceTicks;
        }

        attacker.Registry.Hits.Enqueue(attacker);

        // The reference adds the hit to the attack packet whether it lands or misses, and broadcasts the packet as soon as the attack starts.
        WorldVisibility.BroadcastAttack(attacker, target, damage, HitFlags(soulShot, soulShotGrade, critical, missed, shield));
        return new AttackStart(null, hit);
    }

    /// <summary>
    /// Lands the attacker's pending hit if its tick has come. The hit is dropped when the attacker or the target has died since the attack started, and
    /// the outcome is returned when the hit lands, or null when none is due.
    /// </summary>
    public static AttackOutcome? Tick(Creature attacker)
    {
        var hit = attacker.Attacks.Hit;
        if (hit is null || attacker.Registry.Clock.GameTicks < hit.DueTick)
        {
            return null;
        }

        attacker.Attacks.Hit = null;
        if (attacker.IsDead || hit.Target.IsDead)
        {
            return new AttackOutcome(Missed: true, Damage: 0, Critical: false, Shield: ShieldDefence.Failed, ReflectedDamage: 0, Killed: false);
        }

        if (hit.Missed)
        {
            // The reference's onHitTimer starts the automatic attack of a character that a blow missed as well, and starts the attacker's only on a hit.
            if (hit.Target is Player evader)
            {
                evader.StartClientAutoAttack();
            }

            attacker.NotifyAttackAvoid(hit.Target);
            return new AttackOutcome(Missed: true, Damage: 0, Critical: false, Shield: hit.Shield, ReflectedDamage: 0, Killed: false);
        }

        var target = hit.Target;
        var reflected = 0;
        if (!hit.Ranged && !target.IsInvul)
        {
            var reflectPercent = target.CalcStat(Stat.ReflectDamagePercent, 0, null, null);
            if (reflectPercent > 0)
            {
                reflected = Math.Min((int)((reflectPercent / 100.0) * hit.DamageValue), target.MaxHp);
            }
        }

        target.ReduceCurrentHp(hit.DamageValue, attacker, null);

        // The reference's reduceHp starts the automatic attack of the attacker and of the target it hit, unless the target died of the blow.
        attacker.StartClientAutoAttack();
        if (!target.IsDead)
        {
            target.StartClientAutoAttack();
        }

        attacker.NotifyDamage(target, hit.DamageValue, hit.Critical);
        if (reflected > 0)
        {
            attacker.ReduceCurrentHp(reflected, target, null);
            target.NotifyDamage(attacker, reflected, hit.Critical);
        }

        return new AttackOutcome(Missed: false, Damage: hit.DamageValue, Critical: hit.Critical, Shield: hit.Shield, ReflectedDamage: reflected, Killed: target.IsDead);
    }

    /// <summary>
    /// Whether the target is within the attack range of the attacker: the distance between the two bodies, less the radii of both, is within the
    /// physical attack range. Without a weapon the range is the template's.
    /// </summary>
    private static bool InRange(Creature attacker, Creature target)
    {
        var distance = attacker.CalculateDistance2D(target) - attacker.CollisionRadius - target.CollisionRadius;
        return distance <= attacker.PhysicalAttackRange;
    }

    /// <summary>The number of game ticks a delay in milliseconds takes. The reference rounds the delays to its ticks by integer division.</summary>
    private static int ToTicks(int milliseconds) => milliseconds / GameTimeTaskManager.MillisInTick;

    /// <summary>The flag of a hit made with a charged soulshot, which the weapon's grade is added to.</summary>
    private const int HitFlagSoulShot = 0x10;

    /// <summary>The flag of a critical hit.</summary>
    private const int HitFlagCritical = 0x20;

    /// <summary>The flag of a hit a shield met.</summary>
    private const int HitFlagShield = 0x40;

    /// <summary>The flag of a missed hit.</summary>
    private const int HitFlagMiss = 0x80;

    /// <summary>
    /// The flags of a hit as the reference's <c>Hit</c> packs them for <c>Attack</c>: the soulshot with the grade of the weapon in the low bits, the
    /// critical, the shield and the miss. The grade is the weapon's crystal type with S80 and S84 folded into S, as the reference's
    /// <c>getCrystalTypePlus</c> reads it, which is what the port's <see cref="ItemGrade"/> holds.
    /// </summary>
    private static int HitFlags(bool soulShot, int soulShotGrade, bool critical, bool missed, ShieldDefence shield)
    {
        var flags = 0;
        if (soulShot)
        {
            flags |= HitFlagSoulShot | soulShotGrade;
        }

        if (critical)
        {
            flags |= HitFlagCritical;
        }

        if (shield > ShieldDefence.Failed)
        {
            flags |= HitFlagShield;
        }

        if (missed)
        {
            flags |= HitFlagMiss;
        }

        return flags;
    }

    private static AttackStart Refused(AttackRefusal refusal) => new(refusal, null);
}
