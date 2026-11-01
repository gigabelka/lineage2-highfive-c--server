# Skills, effects and the effect list

This page covers M6a, the core of the skill engine: the skill model, the enumerations the datapack names, the catalogue of the 165
effect handlers, the effect base that the handlers of M6d extend, and the effect list of a creature with its stacking, its limits,
its timers and its flags. The reference's description is `ref:docs/18-skills-effects-conditions.md`, and where that document and the
code disagree the code is followed (see [Corrections to the reference's document](#corrections-to-the-reference-s-document)).

Not in this part: casting, target handlers, effect handlers, conditions, channelling, enchanting, the skill trees, and the packets
that show buffs to a client. Each is listed with its milestone under [What is not here](#what-is-not-here).

## The skill model

A datapack skill level becomes a `Skill` (`src/L2.GameServer/Skills/Skill.cs`) when the engine needs it. The level's values are read from
its `StatSet` with the reference's names and defaults. A field with no default fails the level that lacks it, which is the operate type; a
field the datapack gives with a bad name fails too, through the typed names of the enum it belongs to.

The fields group as the reference groups them:

- **Identity:** `Id`, `Level`, `DisplayId`, `DisplayLevel`, `Name`.
- **Type:** `OperateType` (`SkillOperateType`), the magic flag (`IsPhysical`, `IsMagic`, `IsStatic`, `IsDance`), `TraitType`,
  `IsDebuff`, `IsTriggeredSkill`, `Is7Signs`.
- **Costs and timings:** the MP and HP consumed, the item consumed, `CastRange`, `EffectRange`, `HitTime`, `CoolTime`, `ReuseDelay`
  and `ReuseKey`.
- **Abnormal state:** `AbnormalType`, `AbnormalLevel`, `AbnormalTime`, `IsAbnormalInstant`, `StayAfterDeath`, `StayOnSubclassChange`,
  `IsRecoveryHerb`.
- **Power and chance:** `Power`, `PvpPower`, `PvePower`, `MagicLevel`, `LvlBonusRate`, `ActivateRate`, `MinChance`, `MaxChance`,
  `BlowChance`, `BaseCritRate`, `BasicProperty`, `EffectPoint`, `Element` and `ElementPower`.
- **Behaviour:** `IgnoreShield`, `RemovedOnAnyActionExceptMove`, `RemovedOnDamage`, `Overhit`, `DirectHpDamage`, `CanBeDispelled`,
  `IsPvPOnly`, `BlockedInOlympiad`, `IsSuicideAttack`.
- **Channelling:** `ChannelingSkillId`, `ChannelingTickInitialDelay` and `ChannelingTickInterval`. The datapack gives seconds; the port
  keeps milliseconds, so a 2-second interval is 2000.

Predicates that the reference derives from them are methods on `Skill` with the same names: `IsActive`, `IsPassive`, `IsToggle`,
`IsContinuous`, `IsSelfContinuous`, `IsChanneling`, `IsDamage` (the skill's effects include a magical or physical attack, an HP drain, or
a physical attack linked to the HP), `IsAoe`, `HasNegativeEffect`, and `IsHealingPotionSkill`.

`Skill` implements `IFormulaSkill` (M5), so the formulas read a skill through the interface, with the types the formulas use. The power is
read as the reference's float: 1.3 in the datapack is 1.2999999523162842 in the formulas, and a `double` would change every damage by that
rounding.

### Keys and levels

The reference identifies a level by `skillId * 1021 + level` (`Skill.SkillKey`), and every reuse and cache key uses that value. An
enchanted level is an ordinary level whose number is 101 or more: the route is `level / 100` and the step is `level % 100 - 1`
(`EnchantRoute`, `EnchantStep`).

### Duration

`AbnormalTime` is in seconds, as the datapack writes it. The override of `Player.ini` applies when its switch is on:

- a level from 100 to 139 gets the override added to the datapack's time;
- a level below 100, or above 140, gets the override in place of the datapack's time;
- level 140 and a toggle keep the datapack's time.

A passive and a toggle are not timed by the skill: `Formulas.CalcEffectAbnormalTime` (M5) gives them -1, which is no end.

## The enumerations

The names are kept as the datapack writes them. Each enum has a `DatapackNames<T>` table, which maps a name to a member and checks at
start-up that the table and the enum match one to one. The members are PascalCase, so an identifier never contains an underscore.

| Enum | Members | Source | Plan said | Note |
|---|---|---|---|---|
| `AbnormalType` | 337 | `mechanics/skill/AbnormalType.java` | 335 (docs/18) | The stacking key. |
| `TargetType` | 38 | `mechanics/skill/targets/TargetType.java` | 37 (PLAN.md), 38 (docs/18) | Resolved by the target handlers of M6c. |
| `AffectScope` | 15 | `mechanics/skill/targets/AffectScope.java` | 14 (PLAN.md) | `SINGLE` is `SingleTarget`, so no identifier contains `Single`. |
| `AffectObject` | 10 | `mechanics/skill/targets/AffectObject.java` | 9 (PLAN.md) | |
| `EffectType` | 42 | `mechanics/effects/EffectType.java` | 40 (docs/18) | What an effect does. |
| `EffectFlagKind` | 22 | `mechanics/effects/EffectFlag.java` | 22 | A flag is the bit `1 << position`. The name differs from the reference's `EffectFlag` because the analyzers refuse a type named `*Flag`. |
| `SkillOperateType` | 10 | `mechanics/skill/SkillOperateType.java` | 10 | Its predicates are in `SkillOperateTypes`. |
| `SkillFinishType` | 3 | `mechanics/skill/enums/SkillFinishType.java` | | `Normal` runs the end effects; `Removed` and `Silent` do not. |
| `FlyType` | 4 | `mechanics/skill/enums/FlyType.java` | | |
| `TraitType` (M5) | 42 | `mechanics/stats/TraitType.java` | | The names table is in `TraitTypes.Datapack`. |

The plan's counts for the target types, the affect scopes and the affect objects, and the reference document's counts for the effect types
and the abnormal types, were counted from the Java sources in M6a. `EffectTypes`, `AbnormalTypes` and the others are checked by
`SkillEnumsTests`.

## The effect catalogue

`EffectCatalogue` (`src/L2.GameServer/Effects/EffectCatalogue.cs`) holds, for each of the 165 handlers, the three things its class declares
as constants: the type it returns from `getEffectType`, the flags it returns from `getEffectFlags`, and whether `isInstant` returns true.

- 61 classes override `getEffectType`. `ImmobileBuff` extends `Buff` and takes its parent's type, `BUFF`. The rest are `NONE`.
- 24 classes override `getEffectFlags`.
- 101 classes return true from `isInstant`. An instant effect is applied once and never stays on the list.

The table was read from the reference's handler classes (`dist/game/data/scripts/handlers/skill/effects/*.java`) by a script, and the
tests count the results: 165 entries, 101 instant, 24 with flags. The handlers themselves come with M6d, and each one must return the
same constants; the catalogue is the reference's, so a skill can read an effect's type without the handler being loaded. The
`EffectRegistry` of M4 still names the 165 handlers, and every catalogue name is in it.

An effect whose name the catalogue does not hold cannot be read: `EffectCatalogue.Find` throws `KeyNotFoundException`. The reference drops
such an effect with a warning; the port refuses it, because a silent drop is the failure the plan's registries exist to prevent.

## The effect base

`Effect` (`src/L2.GameServer/Effects/Effect.cs`) is the base of every effect. The catalogue gives it its type, its flags and its
instant-ness, and the datapack's `ticks` attribute gives its tick count. Its hooks have the reference's defaults:

| Hook | Default | Called |
|---|---|---|
| `CalcSuccess` | true | An instant effect, before it starts. |
| `CanStart` | true | A continuous effect, before it joins a buff. |
| `OnStart` | nothing | When the effect starts. |
| `OnActionTime` | false | On each tick. A toggle whose tick returns false stops. |
| `OnExit` | nothing | When a continuous effect ends. |

The effect's stat functions come from its `<add>`, `<sub>`, `<mul>`, `<div>`, `<set>` and `<share>` children (`EffectFuncs`). The
function's order is the datapack's, or the operation's default, which is the reference's `StatFunction` table. An effect's functions are
owned by the effect, so the effect list takes them back by the effect when it ends.

`IEffectFactory` creates an effect from its datapack template when the effect is first applied, not when the skill is loaded. The
production factory, `DatapackEffectFactory`, names the effect it cannot make: every one of the 165 is a stub until its wave of M6d lands.
So the datapack loads in full, and a skill whose effect has no handler fails only when it is applied.

### Scopes

A skill's effects are kept by scope (`EffectScope`, from the datapack's element names): `General` (`effects`), `Start`, `Self`, `Passive`,
`Channeling`, `Pvp`, `Pve` and `End`. `Skill.ApplyEffects` follows the reference:

- A target application puts the general effects on the target, the PvE effects when a player hits a monster, the PvP effects when a
  player hits a player, and the channelling effects. An instant effect lands at once; a continuous one joins a buff, and the buff joins the
  target's list when the skill's operate type continues and the chance rolls. A toggle always continues.
- A self application gives the self effects to the caster.
- A passive gives the passive effects to the caster, and the passive is kept apart from the buffs.
- An invulnerable target refuses a skill that harms it.

## The effect list

`EffectList` (`src/L2.GameServer/Effects/EffectList.cs`) is the effect list of a creature, as `Creature.Effects`. It keeps the buffs, the
triggered buffs, the dances, the toggles, the debuffs and the passives in separate lists, each in the order its buffs were added. Each
buff is a `BuffInfo`: one skill's continuous effects on one creature, with its abnormal time and its timers.

### Adding

A buff is added by `EffectList.Add`, with the reference's rules in the reference's order:

1. A blocked abnormal type refuses it, without a trace.
2. A passive replaces the passive of the same skill, goes on the passive list, and does not count in the flags.
3. A dead creature takes no other buff.
4. An abnormal type of `None` replaces the buff of the same skill. Otherwise the stacking rule applies (below).
5. The buff limits apply to a buff that is not a debuff, a toggle or a Seven Signs skill, and does not stack with a buff of its type.
6. The buff joins its list, its effects start, its timers start, and the flags are recomputed.

**Stacking.** Buffs stack by abnormal type. A new buff of a type that is held:

- is refused, without a trace, when its abnormal level is lower than the held one's;
- replaces the held one when its level is equal or higher. The held one ends with the normal finish, so its exit and its end effects run;
- as a herb (`IsAbnormalInstant`) replaces a held herb, or is set aside behind a held buff that is not a herb. A set-aside buff is not in
  use: its stats are gone, its effects do not act, and its time still runs. It does not count in `BuffCount`, but its flags still count, as
  in the reference. When the herb ends, the first set-aside buff of its type comes back into use.

**Limits.** The creature's buff limit is `Player.ini`'s `MaxBuffAmount` plus the level of Divine Inspiration (skill 1405) it knows. The
dance limit is `MaxDanceAmount` and the triggered-buff limit is `MaxTriggeredBuffAmount`. When a new buff would pass its limit, the oldest
buffs of its kind go first. A healing potion takes no buff slot.

### Removing and ending

`Remove(type, buff)` takes a buff off its list and ends it with a finish type. `Normal` is the time running out, and runs the buff's
end effects. `Removed` is a removal by another effect, a dispel, or a stacking replacement, and runs none. Each buff's `StopAllEffects`
takes the stats off, and calls the exit of each continuous effect that is not instant.

The bulk removals are `StopAllEffects`, `StopAllBuffs`, `StopAllToggles`, `StopAllDances`, `StopAllDebuffs`,
`StopAllEffectsExceptThoseThatLastThroughDeath` (the death, which `Creature.Die` calls), `StopEffectsOnAction` (the skills that end on any
action but a move), `StopEffectsOnDamage` (the skills that end on damage, unless the creature sleeps) and `StopEffects(EffectType)`. A
removal by abnormal type is `StopSkillEffects(type, AbnormalType)`, which reports whether one was held.

### Searches and flags

`FindBySkillId`, `FindByAbnormalType` and `FindFirstEffect` search the buffs, the triggered buffs, the dances, the toggles and the debuffs,
in that order, and not the passives. `IsAffected(EffectFlagKind)` reads the mask of every effect on those lists: `IsAffected(Rooted)` is
true while a root is on the creature, and `Creature.IsInvul` is `IsAffected(Invul)`.

## Timers

A buff's abnormal time counts from the game tick it was made on (`BuffInfo.PeriodStartTicks`), and the buff ends on the tick that is that
many seconds later: 3 seconds is 30 ticks, and the buff ends on the 30th tick, not before. The game tick is 100 milliseconds.

An effect with ticks runs `OnActionTime` every `ticks * EffectTickRatio` milliseconds, where the ratio is `Player.ini`'s `EffectTickRatio`
(666 in the shipped file). A tick is rounded up to the next game tick. Two ticks of 666 ms are due at 1332 ms, which is the 14th game tick;
the next, at 2664 ms, is the 27th. A tick that is late runs once for each period it missed.

The timers run from `EffectTaskManager`, one task on the game tick, which the game-world bootstrap starts and stops. A list asks the task to
run it when a timed buff joins it, through a queue that any thread may fill; only the task changes the set of lists it runs, so no lock is
taken in the wrong order. A list leaves the task when it has no timed buff left. The reference runs a task per creature and a task per
effect; the port has one, because the game tick is the only clock the port has.

## Corrections to the reference's document

The counts that `ref:docs/18-skills-effects-conditions.md` and PLAN.md give differ from the reference's code, and the code is followed:

- The reference document gives 40 effect types and 335 abnormal types; the code has 42 and 337. PLAN.md gives 37 target types, 14 affect
  scopes and 9 affect objects; the code has 38, 15 and 10. The document's 38 target types is right.

Two differences of the port from the reference's code:

- The reference's `BuffFinishTask` counts whole seconds. The port compares the game ticks, so a buff ends on the tick its time reaches.
- The reference's `isInvulAgainst(skillId, level)` checks a per-creature map of skills the creature is protected from. The port has no such map;
  it refuses a harmful skill to a creature with the invulnerability flag, which is the reference's other check (`isInvul`). See
  [What is not here](#what-is-not-here).

## What is not here

- **Casting** (`doCast`, the hit and cool times, the MP and item consumption, the reuse check, the range check) comes with the targets of
  M6c, because a cast resolves its targets through the target handlers. `Creature.IsCastingNow` is false until then.
- **Target handlers** (the 38 target types) are M6c. Until then the target type is read and not resolved.
- **Party-scoped affect scope.** `PARTY` is resolved by `PartyScope` (M6b, see [party.md](party.md)). The reference declares `PARTY_PLEDGE` and
  reads it nowhere, so the port has no code for it yet.
- **Effect handlers** (165) are M6d, in waves ordered by how many skills use them. The stub count is still 165.
- **Conditions** (the preconditions of a level, the conditions of an effect and of a function) are evaluated from M6c on. A level that has one
  can be built, and its check throws `NotSupportedException`.
- **Channelling.** The fields are read (`ChannelingSkillId` and the tick times), and the operate types CA1 and CA5 are channelling. The loop
  that casts the channelled skill on each tick runs with the casting.
- **Enchanting** (the books, the success rates, the reset) is M9b. The route and the step of a level are read; the enchant functions
  (`enchant`, `enchanthp`) throw `NotSupportedException` until M9b.
- **Skill trees and the hero, Grand Master and clan flags.** The trees of the special categories are not read by the port yet, so those flags
  are not on `Skill`.
- **Packets.** The buff icons, the abnormal status update and the system messages are not sent. Nothing reaches the client from the list yet.
- **The visual effects** of an abnormal state, the short buff, and the subclass-change stay are not ported.
- **Protection against a skill** (the reference's `isInvulAgainst`). The per-creature map of protected skills is not ported. The effects that
  fill it come with M6d.
- **The skill's own functions.** A func written in a skill's own block is refused at load (M4, see [data-layer.md](data-layer.md)), so no
  skill carries one.

## Tests

`L2.GameServer.Tests` holds the enumeration and name tests (`SkillEnumsTests`), the `Skill` tests, the settings tests, the catalogue and
the stat-function tests, and the effect-list tests, which step the world's tick and check each rule above. `L2.Integration.Tests` builds
every level of the trimmed datapack into a `Skill` with no handler loaded, and reads the shipped `Player.ini`. Without the database the
solution passes 834 tests, and the 22 that need it are skipped.
