# Combat and formulas

This page covers milestone M5: the statistics of a creature, the calculators that compute them, the combat formulas, and the attack flow that uses them.
The reference is `ref:java/.../mechanics/stats/` (`Stat`, `Calculator`, `Formulas`, the 18 formula functions in `functions/formulas/`), the creature's
`CreatureStat` and the attack code of `Creature.doAttack`. The spec in `ref:docs/appendix-d-combat-formulas.md` and `ref:docs/17-combat-and-formulas.md` agrees with
the code in the numbers, and where the two differ the port follows the code, as the plan says (see [What M5 found in the reference](#what-m5-found-in-the-reference)).

## Status

| Part | State |
|---|---|
| The 127 statistics, their datapack names (`StatNames`) | Done |
| Calculators, the generic functions (add, sub, mul, div, set, share) | Done. Enchant and enchant HP come with the items of M9b |
| The base curves of the characteristics, the vitals, the attack, the defence and the speeds | Done, except the paperdoll part of the physical and magical defence (M9a) and the armour-set attribute curves (M9a); the henna curves are in (M9b) |
| Regeneration, physical, blow, backstab, magical and mana damage, the critical and magical critical, attack break, hit and miss, shield, attack and cast speed, the element and trait bonuses | Done |
| Effect success, magical success, magical affect, probability, skill mastery, effect duration, buff and debuff reflection, resurrection share | Done. The cancel and steal functions read the effect list, and come with M6a |
| Attack flow: checks, timings, soulshot, arrows, hit, damage, reflection, attack stance | Done. The hit is landed by the owner of the creature in `AttackFlow.Tick` (see [The attack flow](#the-attack-flow)) |
| Casting, the cubic and the castle, fort, clan hall, festival, siege and Mother Tree branches, karma | Not ported (M6a, O1, or dropped with the content they read) |

## The statistics

`Stat` has the 127 members of the reference, in the reference's order. `StatNames.XmlName` gives the datapack name of each (`pAtk`, `STR`, `runSpd`, ...);
`StatNames.FromXmlName` refuses a name that no statistic has, as malformed data. The function documents of M4 keep the names as text, and
`DatapackRegistryTests.Every_stat_name_in_the_data_is_a_statistic_of_the_stat_enum` checks that every name the data uses resolves.

A creature's statistics live in `CreatureStats`: one `StatCalculator` per statistic. A calculator is an ordered, immutable list of `StatFunc` steps. Adding or
removing a function gives a new calculator, so a set that several creatures share is never changed under them. `NPC` monsters without skills share one
standard set (`BaseCurves.ForNpc`), and a character copies nothing it does not change.

The order is the reference's: functions run in ascending order, and a function is inserted after the functions of the same order.

| Order | Functions |
|---|---|
| 0 | `set`, `enchant` (M9b) |
| 1 | The base curves of the characteristics |
| 20 | `mul` |
| 30 | `add`, `sub`, `share` |
| 40 | `enchanthp` (M9b) |

A statistic with functions is held at 1 when the chain pulls it to zero or below, for the statistics the reference lists: the vitals, the defences, the attacks,
the attack speeds, the shield defence and the six characteristics. A statistic outside that list keeps a negative value, as the reference's does. A statistic
with no functions is its initial value, with no clamp.

## Base values

A creature's chain starts from its base (`CreatureBaseStats`), which has two readers.

- `NpcBaseStats` reads the `stats` block of a monster's template: the characteristics, the vitals, the attack and the defence, the attribute, and the speeds.
  A walk or run speed of zero or less is read as 0.1, which is the reference's rule, so a monster with no speed still moves.
- `PlayerBaseStats` reads the class template (`PlayerTemplates`) and the level-up table (`PlayerLevelUps`). The vitals and the regeneration are read per level.
  The physical defence is the sum of the parts, and the magical defence the sum of the accessories, as the reference sums them. The reference's sum of the
  accessories takes the right finger twice, not the left, and the port keeps that (see below).

The player template now carries the attack, defence, critical, attack speed, attack range, random damage and attack class of the class. Each has the reference's
default when the datapack omits it: attack 0, critical 4, attack speed 300, magical attack speed 333, range 40, random damage 0, and attack class fist. The
level-up rows carry the HP, MP and CP regeneration (`hpRegen`, `mpRegen`, `cpRegen`), and a missing row value is zero.

### The curves

`BaseCurves` holds the curves, one per statistic the reference adds in `Formulas.addFuncsToNewCharacter` and `getStdNPCCalculators`. Each is at order 1.

| Statistic | Curve |
|---|---|
| `MAX_HP` | base times the constitution multiplier |
| `MAX_CP` | base times the constitution multiplier |
| `MAX_MP` | base times the mentality multiplier |
| `POWER_ATTACK` | base times the strength multiplier and the level modifier |
| `MAGIC_ATTACK` | base times the square of the intelligence multiplier and of the level modifier |
| `POWER_DEFENCE` | base times the level modifier (the paperdoll part is M9a) |
| `MAGIC_DEFENCE` | base times the mentality multiplier and the level modifier (the paperdoll part is M9a) |
| `CRITICAL_RATE` | base times the dexterity multiplier and 10 |
| `MCRITICAL_RATE` | base times the wit multiplier and 10. A character with no weapon in hand keeps its base |
| `ACCURACY_COMBAT` | the square root of the dexterity times 6, plus the level, with steps above levels 69 and 77 |
| `EVASION_RATE` | as the accuracy, with the character's steeper term from level 70, and the monster's flat +2 above 69 |
| `POWER_ATTACK_SPEED`, `MAGIC_ATTACK_SPEED` | base times the dexterity, or the wit, multiplier |
| `MOVE_SPEED` | base times the dexterity multiplier |

`BaseStatBonus.Get` reads the table of `stats/statBonus.xml`. A value above the table's last row reads the last row, where the reference's array would fail.

## The creature getters

`Creature` exposes the statistics the formulas and the packets read. Each is the calculator's value, with the reference's cap or rounding.

| Getter | Value |
|---|---|
| `MaxHp`, `MaxMp`, `MaxCp` | `(int)` of the calculator over the base for the level |
| `Str`, `Dex`, `Con`, `Int`, `Wit`, `Men` | `(int)` of the calculator over the base characteristic |
| `PAtk(target)`, `MAtk(target, skill)` | calculator; a raid's base has the raid multiplier; capped by `MaxPAtk`, `MaxMAtk` |
| `PDef(target)`, `MDef(target, skill)` | calculator; a raid's base has the raid multiplier; the class multiplier of the target applies to a character |
| `CriticalHit(target, skill)` | calculator, capped by `MaxPCritRate`, rounded half up |
| `MCriticalHit(target, skill)` | calculator times ten, truncated after each step, capped by `MaxMCritRate` |
| `Accuracy`, `EvasionRate(target)` | calculator, rounded half up; evasion capped by `MaxEvasion` |
| `PAtkSpd`, `MAtkSpd` | calculator, rounded half up; magical capped by `MaxMAtkSpeed` |
| `ShldDef` | `(int)` of the shield defence |
| `WalkSpeed`, `RunSpeed`, `SwimWalkSpeed`, `SwimRunSpeed`, `MoveSpeed` | calculator over the base; zero when the base is zero or less. `MoveSpeed` is the run speed when `IsRunning`, else the walk speed |
| `RandomDamageMultiplier()` | `1 + draw / 100`, where the draw is between minus and plus the random damage: the weapon's, or `5 + sqrt(level)` with no weapon |
| `AttackElement`, `AttackElementValue`, `DefenseElementValue` | the power and the resistance of the six elements; `AttackElement` is -2 when every power is zero, as the reference returns |
| `IsBehind(target)`, `IsInFrontOf(target)`, `CalculateDirectionTo(point)` | from the headings; see `Geometry` |
| `PhysicalAttackRange` | calculator over the template's range with no weapon, or zero with one (the weapon's range comes with M9a) |

## The formulas

`Formulas` is a static class, split by topic in `src/L2.GameServer/Stats/Formulas.*.cs`. A formula returns its value, and a message that the reference sends
to the client is left out: the packet layer reports the outcome. The constants are the reference's: 76 and 77 in the physical damage, 91 in the magical, 80 and
2 in the hit, 1.458 for the blow soulshot, 1.2, 1.1 and 1.0 for the position, 1.3 for the shield bow bonus, 333 and 300 in the cast times, and 470000 and
2700 in the attack delay.

| Topic | Methods | Notes |
|---|---|---|
| Regeneration | `CalcHpRegen`, `CalcMpRegen`, `CalcCpRegen`, `HpRegeneratePeriod` | The posture: 1.1 standing, 0.7 running, 1 walking. The sitting 1.5 has no state yet. The festival, siege, residence and Mother Tree bonuses are not ported |
| Damage | `CalcPhysDam`, `CalcBlowDamage`, `CalcBackstabDamage`, `CalcMagicDam`, `CalcManaDam`, `CalcDamageReflected`, `CalcFallDam` | The cubic variant is not ported. The reflection returns the damage and the number of hits, and the caller applies them |
| Critical | `CalcCrit`, `CalcMCrit`, `CalcAtkBreak` | Rates on the scale of 1000 |
| Speed | `CalcPAtkSpd`, `CalcAtkSpd` | |
| Hit and shield | `HitChance`, `CalcHitMiss`, `CalcShldUse`, `CalcBlowSuccess`, `CalcPhysicalSkillEvasion`, `CalcLvlBonusMod` | `HitChance` is the pure part of the hit and the roll is in `CalcHitMiss` |
| Effects | `CalcEffectSuccess`, `CalcMagicSuccess`, `CalcMagicAffected`, `CalcProbability`, `CalcSkillMastery`, `CalcEffectAbnormalTime`, `CalcBuffDebuffReflection`, `CalculateSkillResurrectRestorePercent` | `CalcMagicAffected` keeps the reference's unchecked formula |
| Traits and elements | `CalcAttributeBonus`, `CalcGeneralTraitBonus`, `CalcWeaponTraitBonus`, `CalcAttackTraitBonus` | |

The shield (`ShieldDefence`) is failed (0), succeeded (1) or a perfect block (2). A perfect block gives a physical or magical damage of 1, not 0, as the reference does.

### Regeneration

`RegenerationTaskManager` (M11) applies the three formulas to the creatures of the world. Each creature gets one step every three seconds
(`Formulas.HpRegeneratePeriod`) while its HP, MP or CP is below the maximum: a character gets all three, a monster and a summon their HP and MP. A step is
clamped at the maximum, and a creature that is full or dead is left alone. The reference runs one task for each creature, started when a vital drops and
stopped when every vital is full; the port has one task for all creatures, and counts each creature's three seconds from the moment it was first seen
below its maximum. The status update reaches the characters that have selected the creature (`StatusUpdate`, see [visibility.md](visibility.md)); the attack packets that show the swing and the damage numbers to a client are not ported.

Trait arrays are read through `CreatureStats`. The reference never writes its trait arrays, so every trait is at its default, 1, and no creature has an
invulnerability or a counted trait. The formulas read them in full, so a later writer needs no change to them.

### Class multipliers

A character's class selects its multipliers from `Custom/ClassBalance.ini`. The table is by class id: the entries are `classId*value`, separated by `;`, and an
absent class is 1. The shipped file has no entries, so every multiplier is 1. The reference also takes a class's enum name; the port takes the number, and
refuses a name with the key and entry (`ClassBalance`).

## The attack flow

`AttackFlow.Start(attacker, target, skill)` decides an attack when it starts, as the reference's `doAttack` does, and `AttackFlow.Tick(attacker)` lands the hit
when its tick has come. The owner that calls it is the `HitTaskManager`, started by the game world.

1. **Refusals.** A dead attacker or target, or an invulnerable target, is refused as `Dead`. An attacker still in its attack, or with a bow not yet ready, is
   `Busy`. A target beyond the physical range, less both collision radii, is `OutOfRange`. A bow with no arrow is `NoAmmunition`. The range check is the
   AI's in the reference; the port checks it here, so an attack cannot skip it.
2. **Timings.** `timeAtk = (int)(500000 / PAtkSpd)` milliseconds, and the hit comes at half of it. A melee attack ends at `timeAtk`. A bow hits at `timeAtk`,
   ends at the half, and is ready again after `timeAtk`. The reference's delays are in nanoseconds; the port keeps game ticks of 100 ms, so a hit lands on the
   tick that the delay divided by 100 gives, as the reference's integer division gives it.
3. **The decision.** The hit or miss (`CalcHitMiss`), then the shield (`CalcShldUse`), the critical (`CalcCrit`) and the damage (`CalcPhysDam`), with the
   soulshot if one is charged. The damage is truncated to a whole number, as `(int)` in the reference. A bow's damage is also scaled by the distance when
   `DistanceBowDamage` is on.
4. **The spend.** A bow spends an arrow at the start, whether or not the attack hits. A soulshot is spent at the start too.
5. **The stance.** A character that attacks, and a character that is attacked, is in the attack stance for 15 seconds. The stance is the time
   `Attacks.StanceEndTick`. The reference keeps the stance in a task manager; the port has no task, because the time says whether the stance is on.
6. **The landing.** `Tick` applies the hit when it is due. A hit on a dead target is dropped. Otherwise the target takes the damage, the attacker takes the
   reflected part of it when the target reflects (`REFLECT_DAMAGE_PERCENT`), and the outcome says whether the target died.

`HitTaskManager` calls `Tick` each game tick for every creature that has started an attack, whether it is a monster or an agent. Before M8 nothing
called it in the running server, so no physical hit landed in the game: the attacks were decided and their damage was never applied (found in M8, fixed there).

`Creature.ReduceCurrentHp` follows the reference's `CreatureStatus.reduceHp`: a dead creature takes no further damage, a positive value is subtracted and
the HP is clamped at zero, and the creature dies when less than half a point is left. The clamp is observable through the bridge, whose observation carries
the HP as a ratio: before it, a corpse that a second blow reached went negative and the trainer read `tank_hp_before=-0.04` (found by the `train_ppo` run
of M11, fixed there).

`Creature.IsAttackingNow` is `GameTicks < Attacks.AttackEndTick`. `Creature.Ammunition` is null for every creature until the arrows of M9a. `PAtkSpd` is read
through the calculator, and the bow is `HasActiveWeapon` with a ranged `AttackType`, which the weapon of M9a gives.

## Settings

`CombatRules` reads the keys below. The percentages are divided by 100 when they are read, as the reference divides them.

| Key | File | Field | Default |
|---|---|---|---|
| `HpRegenMultiplier`, `MpRegenMultiplier`, `CpRegenMultiplier` | `Player.ini` | `HpRegenMultiplier` and the others | 100 |
| `RaidHpRegenMultiplier`, `RaidMpRegenMultiplier` | `NPC.ini` | `RaidHpRegenMultiplier` and the others | 100 |
| `RaidPDefenceMultiplier`, `RaidMDefenceMultiplier`, `RaidPAttackMultiplier`, `RaidMAttackMultiplier` | `NPC.ini` | the same names | 100 |
| `RandomizeAutoAttackDamage`, `RandomizePhysicalSkillDamage`, `RandomizeMagicalSkillDamage` | `Player.ini` | the same names | true |
| `AltShieldBlocks` | `Player.ini` | `ShieldBlocks` | false |
| `AltPerfectShieldBlockRate` | `Player.ini` | `PerfectShieldBlockRate` | 10 |
| `MagicFailures` | `Player.ini` | `MagicFailures` | true |
| `AltGameCancelByHit` | `Player.ini` | `CancelCast`, `CancelBow` | `Cast` (`cast` or `all` cancels a cast; `bow` or `all` a bow) |
| `CalculateMagicSuccessBySkillMagicLevel` | `Player.ini` | the same name | true |
| `DistanceBowDamage` | `Player.ini` | the same name | false |
| `MaxPAtk`, `MaxMAtk`, `MaxPCritRate`, `MaxMAtkSpeed`, `MaxEvasion`, `MaxMCritRate` | `Player.ini` | the same names | 999999, 999999, 500, 1999, 250, 200 |
| `MinNPCLevelForDmgPenalty`, `MinNPCLevelForMagicPenalty` | `NPC.ini` | `MinNpcLevelForDmgPenalty` and the other | 78 |
| `DmgPenaltyForLvLDifferences`, `CritDmgPenaltyForLvLDifferences`, `SkillDmgPenaltyForLvLDifferences`, `SkillChancePenaltyForLvLDifferences` | `NPC.ini` | the penalty lists | as shipped |
| `DebuffDurationUsesResists` | `General.ini` | the same name | true |
| `EnableFallingDamage` | `General.ini` | `EnableFallingDamage` | true |

The class multipliers are read from `Custom/ClassBalance.ini`. Together with the rules they form `CombatSettings`, which the host reads with the other
configuration and passes to the world, which holds the `CombatTables` (`WorldRegistry.Combat`).

## Deviations and deferrals

- **The paperdoll.** The reference takes the base defence of each worn slot away from a character's physical and magical defence (`FuncPDefMod`,
  `FuncMDefMod`). The port keeps the class's whole base defence and adds the worn items' own stats through their functions, so the defence is too high by
  the worn slots' base defence.
- **Henna and armour set.** The henna curves (`HennaFunc`) and the armour-set attribute bonuses (`ArmorSetFunc`) are in code since M9b, as is the enchant
  of an item (`EnchantFunc`, `EnchantHpFunc`).
- **Sieges.** `FuncGatesPDefMod` and `FuncGatesMDefMod` read the seven signs, which are not ported.
- **Champions.** `ChampionMonsters.ini` is not read. The sandbox spawns no champions, so no champion multiplier is applied.
- **Residences and festivals.** The regeneration bonuses of clan halls, castles, forts and the festival are not ported.
- **Casting.** The casting time formula is used by the casting of M6d, which is in code (see [skills-effects-conditions.md](skills-effects-conditions.md)).
- **Cancel and steal.** `calcCancelStealEffects` and `calcCancelSuccess` are in `Formulas.Effects.cs`, and their handler, `DispelByCategory`, is in the third wave of M6d (see [skills-effects-conditions.md](skills-effects-conditions.md)).
- **Cubics** are not ported; they are not in the sandbox.
- **Messages.** The formulas do not send the system messages the reference sends with them.
- **Time.** The attack times are game ticks of 100 ms. The reference keeps nanoseconds, so a hit can land a tick later than the reference's.
- **Effect and abnormal state.** The effect formulas read the skill through `IFormulaSkill`, which `Skill` implements. The effect list is M6a's, see [skills-effects-conditions.md](skills-effects-conditions.md).
- **Shared calculators.** `Creature.Stats` is per creature, and the standard set of a monster without skills is shared between the monsters that
  use it, as the reference shares its set; a change copies the calculator first.

## What M5 found in the reference

- The physical damage draws the random damage twice when randomisation is on for the attack: once under the attack's switch and once unconditionally
  (`Formulas.calcPhysDam`, lines 803 to 808). The appendix says the second draw depends on the switch; the code does not. The port draws it twice.
- The magical damage's failure path calls `calcMagicSuccess` a second time for the half-or-one choice, so the second roll decides the half
  (`calcMagicDam`, line 972).
- `PlayerTemplateData` sums the accessories' magical defence with `baseMDefrfinger` twice and no `baseMDeflfinger`. The port keeps the sum.
- `calcMagicAffected` carries a `TODO: CHECK/FIX THIS FORMULA UP!!` note. The port keeps the formula as written.
- `FuncDiv` catches an exception for a zero divisor, but a double division does not throw, so the reference gives infinity. The port does the same.
- The reference truncates the physical damage to an integer before the hit timer (`(int) Formulas.calcPhysDam`). The docs do not say so.
- `Stat.valueOfXml` throws for an unknown name, and the datapack's function documents keep the names as text. The port resolves them with `StatNames`.

## Verification

- `StatTests`, `StatCalculatorTests`, `CreatureStatsTests` and `CombatRulesTests` check the 127 statistics, the order of the functions, the copy on write,
  the clamp, the curves for a monster of level 40 and a fighter of level one, and the settings.
- `RegenFormulaTests`, `DamageFormulaTests` and `ChanceFormulaTests` check the formulas against the numbers that the reference's expressions give for the same
  inputs. The random draws are fixed by the inputs: a weapon with zero random damage, a target in front, and rules with the magical failure off. The
  formulas that roll are checked through the part that does not roll.
- `AttackFlowTests` checks the refusals, the timings, the stance, the soulshot and the arrow, and the landing of a hit at its tick.
- `DatapackRegistryTests` reads the base values of all 5,310 monster templates, the reference's numbers for the Timak Orc (20583), and resolves every stat name of
  the data.
- `CombatWiringTests` reads the shipped configuration into the settings, and builds the world through the dependency container with its tables.

`appendix-d-combat-formulas.md` has no worked examples with numbers, so the expected values here are the reference's expressions evaluated for the test's
inputs, not numbers printed in the spec. The real-client check of M5 (a character trading hits with a spawned monster) is not run: there is no client on this
machine.
