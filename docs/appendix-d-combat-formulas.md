# Appendix D — combat formulas

A lookup for the numbers and the entry points. The narrative, the deviations and the settings are in
[combat-and-formulas.md](combat-and-formulas.md); this appendix is the quick reference to the same code (`src/L2.GameServer/Stats/`).

## The statistics

- `Stat` has the reference's 127 members, in its order. `StatNames.XmlName` maps each to its datapack name; `StatNames.FromXmlName` refuses an
  unknown name.
- A creature holds one immutable `StatCalculator` per statistic in `CreatureStats`.
- Function orders: 0 `set`/`enchant`, 1 base curves, 20 `mul`, 30 `add`/`sub`/`share`, 40 `enchanthp`. `enchant` and `enchanthp` are M9b.
- A statistic with functions is held at 1 when the chain reaches zero or below for the reference's list of clamped statistics (the vitals, the
  defences, the attacks, the attack speeds, the shield defence, the six characteristics).

## Base values

| Source | Reader |
|---|---|
| A monster's `stats` block | `NpcBaseStats` |
| A class template and the level-up table | `PlayerBaseStats` |
| The characteristic bonus table `stats/statBonus.xml` | `BaseStatBonus.Get` |
| The reference's curves | `BaseCurves` (order 1) |

A walk or run speed of zero or less is read as 0.1, as the reference does.

## The methods

| Family | Methods | File |
|---|---|---|
| Damage | `CalcPhysDam`, `CalcBlowDamage`, `CalcBackstabDamage`, `CalcMagicDam`, `CalcManaDam`, `CalcDamageReflected`, `CalcFallDam` | `Formulas.Damage.cs` |
| Critical | `CalcCrit`, `CalcMCrit`, `CalcAtkBreak` | `Formulas.Crit.cs` |
| Speed | `CalcPAtkSpd`, `CalcAtkSpd` | `Formulas.Crit.cs` |
| Hit and shield | `HitChance`, `CalcHitMiss`, `CalcShldUse`, `CalcBlowSuccess`, `CalcPhysicalSkillEvasion`, `CalcLvlBonusMod` | `Formulas.Hit.cs` |
| Effects | `CalcEffectSuccess`, `CalcMagicSuccess`, `CalcMagicAffected`, `CalcProbability`, `CalcSkillMastery`, `CalcEffectAbnormalTime`, `CalcBuffDebuffReflection`, `CalcCancelStealEffects`, `CalcCancelSuccess`, `CalculateSkillResurrectRestorePercent` | `Formulas.Effects.cs` |
| Regeneration | `CalcHpRegen`, `CalcMpRegen`, `CalcCpRegen` (`HpRegeneratePeriod = 3000` ms) | `Formulas.Regen.cs` |
| Traits and elements | `CalcAttributeBonus`, `CalcGeneralTraitBonus`, `CalcWeaponTraitBonus`, `CalcAttackTraitBonus` | `Formulas.Traits.cs` |

The creature's getters (`PAtk`, `MAtk`, `PDef`, `MDef`, `CriticalHit`, `MCriticalHit`, `Accuracy`, `EvasionRate`, `PAtkSpd`, `MAtkSpd`,
`ShldDef`, the four speeds) apply the reference's caps and rounding; see [combat-and-formulas.md](combat-and-formulas.md#the-creature-getters).

## The constants

The port takes these from the reference's code, which [combat-and-formulas.md](combat-and-formulas.md#the-formulas) records with the methods that
use them.

| Constant | Value | Where |
|---|---|---|
| Physical damage base | 76 | `CalcPhysDam` |
| Blow and backstab base | 77 | `CalcBlowDamage`, `CalcBackstabDamage` |
| Critical damage add | ×77 × 6.1 | `CalcPhysDam` |
| Magical damage base | 91 | `CalcMagicDam` |
| Hit chance | (accuracy − evasion) × 2 + 80, then × 10 × the place bonus, held in 200 .. 980 of 1000 | `HitChance` |
| Soulshot physical | ×2 | `CalcPhysDam` |
| Spiritshot magical | ×2; blessed ×4 | `CalcMagicDam` |
| Blow soulshot | 1.458 | `CalcBlowDamage` |
| Position modifier | 1.2 behind, 1.1 side, 1.0 front | `CalcPhysDam` |
| Shield bow bonus | 1.3 | `CalcShldUse` |
| Critical scale (magic) | 2.5 PvP, 3 PvE | `CalcMagicDam` |
| Cast times | ×333 for a magical skill, ×300 for a physical one | `CalcAtkSpd` |
| Attack delay | 470000 / the attack speed, 2700 when the speed is under 2 | `CalcPAtkSpd` |
| Regeneration posture | 1.1 standing, 0.7 running, 1 walking | `Formulas.Regen.cs` |

## The attack flow

`AttackFlow.Start` decides; `AttackFlow.Tick`, driven by `HitTaskManager` every game tick, lands the hit. The steps, the refusals, the timings and
the stance are in [combat-and-formulas.md](combat-and-formulas.md#the-attack-flow).

## The settings

`CombatRules` reads `Player.ini`, `NPC.ini` and `General.ini`; the class multipliers come from `Custom/ClassBalance.ini`. The complete key table,
with defaults, is [combat-and-formulas.md](combat-and-formulas.md#settings).

## Not in the formulas

The paperdoll part of the defence (M9a/M9b), the armour-set attribute curves (M9a), the siege gates, the champions, the residence and festival
bonuses, the cubics, karma, and the system messages the reference sends. The item enchant and henna curves of M9b are in. Each remaining part is listed
with its milestone in [combat-and-formulas.md](combat-and-formulas.md#deviations-and-deferrals).
