#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/templates/PlayerTemplate.java (the base values of a class, and the level-up curves that give the vitals and the regeneration of each level) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Items;
using L2.GameServer.Stats;

namespace L2.GameServer.Data;

/// <summary>
/// The base values of a character, from the template of its class and the level-up table. The vitals and the regeneration depend on the level, which
/// is why the base is a method of the level and not a value. A character's shield and elements are zero until the items of M9a and M9b give them.
/// </summary>
public sealed class PlayerBaseStats(PlayerTemplate template, PlayerLevelUps levelUps) : CreatureBaseStats
{
    public override int Strength => template.Strength;

    public override int Dexterity => template.Dexterity;

    public override int Constitution => template.Constitution;

    public override int Intelligence => template.Intelligence;

    public override int Wittiness => template.Wittiness;

    public override int Mentality => template.Mentality;

    public override double HpMax(int level) => levelUps.Get(template.ClassId, level).Hp;

    public override double MpMax(int level) => levelUps.Get(template.ClassId, level).Mp;

    public override double CpMax(int level) => levelUps.Get(template.ClassId, level).Cp;

    public override double HpRegen(int level) => levelUps.Get(template.ClassId, level).HpRegen;

    public override double MpRegen(int level) => levelUps.Get(template.ClassId, level).MpRegen;

    public override double CpRegen(int level) => levelUps.Get(template.ClassId, level).CpRegen;

    public override double PAtk => template.PAtk;

    public override double MAtk => template.MAtk;

    public override double PDef => template.PDef;

    public override double MDef => template.MDef;

    public override int CriticalRate => template.CritRate;

    public override int PAtkSpd => template.PAtkSpd;

    public override int MAtkSpd => template.MAtkSpd;

    public override int AtkRange => template.AtkRange;

    public override int RndDam => template.RndDam;

    public override WeaponType AttackType => template.AttackType;

    public override int ShieldDef => 0;

    public override int ShieldRate => 0;

    public override double WalkSpeed => template.Walk;

    public override double RunSpeed => template.Run;

    public override double SwimWalkSpeed => template.SwimWalk;

    public override double SwimRunSpeed => template.SwimRun;

    public override int ElementPower(int element) => 0;

    public override int ElementResistance(int element) => 0;
}
