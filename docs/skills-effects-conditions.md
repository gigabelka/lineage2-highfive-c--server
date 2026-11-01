# Skills, effects and the effect list

This page covers three parts of the skill engine. M6a is the core: the skill model, the enumerations the datapack names, the catalogue of
the 165 effect handlers, the effect base, and the effect list of a creature with its stacking, its limits, its timers and its flags. M6c
is the target handlers: the 34 handlers that select the objects a skill reaches, and the checks they share. M6d, the first three waves, is
the casting of a skill from its start to its landing, the conditions the trainers' skills use, and 53 of the 165 effect handlers. The first
wave (19) is the buffs, the heals, the damage, the holds and the dispel that the four trainer profiles and the roster need; the second (27) is
the restores, the damage variants, the flags and the stat changes whose state the port already has; the third (7) is the cancel of a slot, the
cloak and the immobilised state, and the four triggers, which cast a skill when a creature hits, is hit, avoids an attack or starts a skill. The
reference's description is
`ref:docs/18-skills-effects-conditions.md`, and where that document and the code disagree the code is followed (see
[Corrections to the reference's document](#corrections-to-the-reference-s-document)).

Not in this part: the other 112 effect handlers, channelling, enchanting, the skill trees, and the packets that show buffs and casts to a
client. Each is listed with its milestone under [What is not here](#what-is-not-here).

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
tests count the results: 165 entries, 101 instant, 24 with flags. A handler takes its type, its flags and its instant-ness from this table
through the effect base, so it cannot disagree with the reference, and a skill can read an effect's type without the handler being
loaded. The `EffectRegistry` of M4 still names the 165 handlers, and every catalogue name is in it.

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
production factory, `DatapackEffectFactory`, makes the 53 effects of the first three waves through the table `EffectHandlers`, and names any
other effect it cannot make: those 107 are stubs until their waves (the M7 wave and the M10a `Summon` have been done since). So the datapack loads in full, and a skill whose effect has no handler
fails when the effect is created, which a cast does before it spends anything (see [Casting](#casting)).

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

## Casting

`SkillCastFlow` (`src/L2.GameServer/Skills/SkillCastFlow.cs`) casts a skill as the reference's `beginCast`, `checkDoCastConditions` and magic
finalizer do, without the packets. `Start` checks, in the reference's order:

1. The caster is alive (`Dead`), and the skill is not a passive (`Passive`).
2. A channelled skill is refused with `NotSupportedException`: the channelling loop comes later. A skill that spends an item is refused with `ItemMissing` when the caster does not hold the count, and otherwise the count is taken from its inventory when the cast starts (M10a).
3. The effects of the skill are created now. A stub effect throws here, before the caster changes anything.
4. A toggle that is running is stopped, and the result says so (`Toggled`).
5. The caster is not casting (`Busy`), not in the reuse delay of the skill (`Reuse`), and, for a magic skill that is not static, not muted (`Muted`). A
   character that asks for another skill while a cast is under way is refused `Busy`, but the skill is kept as its queued skill, and it starts when the
   running cast lands. The same skill again, or one in its reuse delay, is not kept. A cast that starts clears the queue, and an aborted cast does not
   start it.
6. The MP covers the skill's cost and its initial cost (`NotEnoughMp`), and the HP is above the skill's HP cost (`NotEnoughHp`).
7. The preconditions of the level hold for the caster and the target (`Conditions`, see [Conditions](#conditions)).
8. The objects the skill reaches are decided, and the cast's target is chosen as the reference does: an aura or a ground skill is aimed at the
   caster; an area-summon skill at the caster's summon; a skill that reaches the caster or a group, a continuous buff or a heal at the first object
   it reaches; any other skill at the target the caster chose. No target is refused (`NoTarget`).
9. The target is within the cast range, measured from the caster to the target's edge, or to the point of a ground skill (`OutOfRange`). A skill of
   range zero or less has none.
10. The effects that end on an action stop, the initial MP is spent, the reuse delay starts, and the cast is queued with `SkillCastTaskManager`.

The cast takes its hit time plus its cool time. A skill that is not static goes through the attack speed; a magic skill with a spiritshot
charged takes 60 per cent of that; a magic skill is raised to 550 ms when its base is over 550 ms, and a physical one to 500 ms when its base
is 500 ms or more, so the client can show the animation. The
cast lands at the game tick that many milliseconds later, and a damage can break it only until two ticks before that (`CanAbortCast`).

`Tick` lands a cast when its tick comes, and `SkillCastTaskManager` calls it on each game tick, as the `EffectTaskManager` does for the effects:

- A dead caster's cast does not land.
- The rest of the MP is spent. A caster with too little MP at that point does not land: the reference's magic finalizer aborts it.
- The HP cost is taken from the caster.
- The skill is applied to each target: the effects with their chances, and the buff or debuff reflection of the target, which sends the
  effects back to the caster. A toggle that is already running is not applied again.
- The self effects land on the caster, and a self effect that is already on it is replaced.
- The shot the skill uses is spent: the spiritshot for a magic skill, the soulshot for a physical skill with a physical attack.
- A suicide skill kills its caster.

A magic or static cast is broken by a damage that reaches it before its interrupt tick (`Creature.BreakCast`); a physical one is not. An attack
is broken by `BreakAttack`. The state is on the creature: `Cast` (null when none), `IsCastingNow`, `CanAbortCast`, `IsSkillDisabled` and
`DisableSkill` (the reuse, by the skill's reuse key), `MpConsumeOf` and `MpInitialConsumeOf` (the MP through the consumption functions and the rate
of the skill's kind), `ReduceCurrentMp`, and `MaxRecoverableHp`, `MaxRecoverableMp` and `MaxRecoverableCp`.

Not in the casting, with its milestone: the channelling loop (a later part of M6d); the item a skill spends (M9a); the move of a character to a
target that is out of range, which the client and the AI do (M7 and M8); the raid curse, and the blocks of a raid's heal and buff, which need
the raid's AI of M7; the Olympiad, event and auto-play checks; the `isOverhit` flag and the attack after a cast (`nextActionIsAttack`); the
recharge of the automatic shots; the line of sight of a ground skill, which needs the geodata; and the messages of the cast, which the packet
layer sends.

## The first effect wave

The first wave is the 19 effect handlers the four trainer profiles and the Timak and Ragna roster use, in `EffectHandlers`
(`src/L2.GameServer/Effects/EffectHandlers.cs`), with the classes in `src/L2.GameServer/Effects/Handlers/`. The reference's classes are in
`ref:dist/game/data/scripts/handlers/skill/effects/`, and each file names the ones it ports.

| Effect | File | What it does |
|---|---|---|
| `Buff` | `BuffEffects.cs` | Its stat functions are its effect. It keeps ticking only while its skill is a passive or a toggle. |
| `Debuff` | `BuffEffects.cs` | A buff of the harmful kind. |
| `DefenceTrait` | `BuffEffects.cs` | Scales the resistance to each trait its values name (`-50` halves it); a value of 100 or more makes the creature immune. Both are taken back when the buff ends. |
| `MpConsumePerLevel` | `BuffEffects.cs` | The upkeep of a toggle: on each tick, the power times the ticks times (level − 1) / 7.5, in MP. A toggle stops when the MP does not cover a tick. |
| `Root` | `ControlEffects.cs` | Stops a movement under way; the flag holds the creature. |
| `Sleep` | `ControlEffects.cs` | Aborts the attack and the cast of the creature; the flag holds it. |
| `Stun` | `ControlEffects.cs` | The flag holds it. It does not start on a raid. |
| `Heal` | `HealEffects.cs` | The power, plus the square root of the caster's magic attack times the shot multiplier, for a skill that is not static, through the heal effect of the target. A magic critical triples it, and a character's class multiplies it for a skill that spends no item. |
| `CpHeal` | `HealEffects.cs` | CP, up to the recoverable maximum. |
| `ManaHeal` | `HealEffects.cs` | MP through the MP charge function, unless the skill is static, up to the recoverable maximum. |
| `ManaHealByLevel` | `HealEffects.cs` | The same, less above the skill's level: 90 per cent at six levels above, 10 per cent at fourteen, and nothing from fifteen. |
| `HpByLevel` | `HealEffects.cs` | The caster's own HP, up to its maximum. The reference's effector is the one healed. |
| `MagicalDamage` | `DamageEffects.cs` | The magic damage of the formulas. It may break the target's attack and cast, the target's vengeance may send it back, and a suicide skill kills its caster. |
| `PhysicalDamage` | `DamageEffects.cs` | The physical damage of the formulas, unless the target evades it. A critical when the skill's base rate is positive. A physical reflection. |
| `HpDrain` | `DamageEffects.cs` | A magic damage whose part past the target's CP the caster takes as HP, by the power. |
| `FatalBlow` | `DamageEffects.cs` | A blow damage, doubled on a critical, when the blow rolls. |
| `DamOverTime` | `DamageEffects.cs` | The power, times the ticks, from the target's HP on each tick. It stops short of killing, unless `canKill` says it may. |
| `Resurrection` | `RecoveryEffects.cs` | A character's resurrection of a dead character offers it (`Player.PendingRevive`, with the restore of the skill's power). The answer is a packet, which is not ported. A monster's or a summon's resurrection is refused until M7 and M10a. |
| `DispelBySlot` | `RecoveryEffects.cs` | Takes off the buffs of the named abnormal types whose level is at most the given one, or every one when the given level is negative. |

Three shared rules of the wave:

- A damage that lands on a raid does not break the raid's attack or cast, as in the reference.
- The formulas draw random rolls (the critical, the shield, the magic failure), so the tests check the direction and the relation of an attack,
  and not its value. The damage over time has no roll, and its value is exact.
- The reference's packets and the AI notifications of an effect (`notifyDamageReceived`, the root's and the sleep's AI wake) are not sent. The
  damage, the heal and the stats are the reference's.

What is not in the wave, and the milestone that brings each:

- `GetAgro`, `TargetMe` and `DeleteHate` (the trainers' Aggression and Peace) need the hate list of the AI: done in M7 (see [ai-and-sandbox.md](ai-and-sandbox.md)).
- `ConsumeBody` (Corpse Life Drain) needs the decay of a corpse: done in M7.
- `Summon` (Summon Kat the Cat) is done in M10a, as [pets-and-summons.md](pets-and-summons.md) describes. `SummonPet` needs the pets of M10b. The servitor's heal and recharge are ordinary heal and mana effects, which the first wave has.
- The other handlers are stubs until their waves, listed under [The second effect wave](#the-second-effect-wave). The counter is
  `EffectRegistry.Count` less `EffectHandlers.Count`, which is 119 after the second wave, and the datapack test asserts it.

Where the port differs from the reference, and why:

- The weapon's crystal grade multiplies a heal by a magic skill when the weapon is S80 or S84 grade. The port has no weapon grade until M9a. The
  trainers wear C-grade weapons, which give the multiplier of no weapon, so their heals are the reference's.
- A raid is not stunned. The reference leaves the flag unset and keeps the buff with no effect; the port does not start the effect, so the buff
  holds only an empty entry, which the reference also keeps (the reference's `EffectList.add` takes an empty buff).

## The second effect wave

The second wave is 27 more handlers, in the same table and the same files. They are the restores over time and by percentage, the damage
variants, the flags that hold, silence or protect a creature, the stat changes of the maximum HP and CP and of the attack trait, and the
dispels that take off every buff or each type by a chance. None of them needs the state of a later milestone, which is why they come now.

| Effect | File | What it does |
|---|---|---|
| `HealPercent`, `CpHealPercent`, `ManaHealPercent` | `HealEffects.cs` | The datapack's percentage of the maximum, up to the value the target can recover to. A dead target takes none. |
| `HealOverTime`, `CpHealOverTime`, `ManaHealOverTime` | `HealEffects.cs` | On each tick, the power times the ticks, up to the recoverable maximum. A full target is not set. The tick's answer matters only for a toggle. |
| `DamOverTimePercent` | `DamageEffects.cs` | The damage over time, as a share of the HP the target has at each tick instead of the power. The limit to killing is the same. |
| `ManaDamOverTime` | `DamageEffects.cs` | The damage over time, taken from the MP. A toggle stops when the MP cannot pay a tick. |
| `MagicalDamageMp` | `DamageEffects.cs` | The mana damage of the formulas, taken from the MP and never more than the target has. An invulnerable target, or one the formulas do not affect with magic, takes none. |
| `StaticDamage` | `DamageEffects.cs` | The datapack's fixed damage, which the formulas do not change. |
| `CpDamPercent` | `DamageEffects.cs` | A share of the CP of a character. A monster's CP is not touched. |
| `PhysicalSoulDamage`, `MagicalSoulDamage` | `DamageEffects.cs` | The physical and the magic damage, with the souls' multiplier. The port has no souls, so the multiplier is 1; see below. |
| `Lethal` | `DamageEffects.cs` | With a chance, leaves a monster at one HP, or a character at one HP and one CP. A second, smaller chance halves a monster's HP or leaves a character at one CP. Nothing happens to a raid, or to a target more than six levels above the skill. |
| `Invincible` | `ControlEffects.cs` | The invulnerability flag. |
| `SilentMove` | `ControlEffects.cs` | The silent-move flag, and the upkeep of MP on each tick, as a toggle's. |
| `Paralyze`, `Petrification` | `ControlEffects.cs` | The paralysis flag. Its start aborts the attack and the cast and stops the movement (`Creature.StartParalyze`). The petrification adds invulnerability. |
| `Mute`, `PhysicalMute` | `ControlEffects.cs` | The muted flags. The mute aborts the cast. |
| `Fear` | `ControlEffects.cs` | The fear flag, and the abort of a cast that can still be aborted. It starts on a character, a summon and an attackable monster. |
| `BlockAbnormalSlot` | `ControlEffects.cs` | Refuses the buffs of the named abnormal types while it lasts. The buffs the creature already has stay. |
| `MaxHp`, `MaxCp` | `BuffEffects.cs` | The maximum, by a difference (DIFF) or by a percentage (PER), with a heal of the change when the datapack asks for it. The HP or CP is brought back under the maximum when the effect ends. |
| `AttackTrait` | `BuffEffects.cs` | Multiplies the attack's value for each trait class its entries name, while it lasts. |
| `DispelAll` | `RecoveryEffects.cs` | Takes off every effect of the target, a raid included. |
| `DispelBySlotProbability` | `RecoveryEffects.cs` | Takes off the buffs of each named type, once for each, with the datapack's rate. A raid is not dispelled. |

Rules and differences of this wave:

- **Souls.** The reference multiplies a soul skill's damage by 1 + 0.048 for each charged soul, up to the skill's maximum. The port has no souls,
  so a caster has none, and the multiplier is the reference's value for such a caster: 1. When the souls are ported, this is the first
  place to change.
- **Lethal.** The reference's access check of the caster (`canGiveDamage`) is not ported, so every caster may use it. The monster branch is the
  reference's `isMonster` or summon: the port reads the template's type `Monster`, so a guard is left alone, as in the reference.
- **Dispels and the CancelReturn setting.** The reference can give the buffs back after a delay, which is the `CancelReturn` setting of
  `config/Custom/CancelReturn.ini`. The shipped value is `False`, and the port does not read the setting, so the buffs are not given back. The
  transformation part of `DispelBySlotProbability` (the reference's `stopTransformation`) is not ported either, because the transformations are
  dropped with `transformations/`; a transform buff is removed as any other buff.
- **Packets and AI.** `HealOverTime` does not send its regeneration packet. The paralysis, the mute, the physical mute and the fear do not wake
  the creature's AI, which comes with M7, as for the first wave.
- **Stat functions.** `MaxHp` and `MaxCp` add their functions with the order 1 that the reference's `FuncAdd` and `FuncMul` use, owned by the
  effect, so the effect's end takes them back.

What is still a stub, and where it goes. The reasons are the state each one needs:

- `Restoration` (70 uses) and `RestorationRandom` (324): they give items to the character, which needs the inventory of M9a.
- `SummonNpc` (53) and `SummonTrap` (18): a trap and a decoy are summoned NPCs of their own, and no milestone of PLAN.md brings them yet. `SummonAgathion` (117) and `SummonCubic` (29) are not in
  a milestone of PLAN.md yet; the cubic data is dropped with `cubics/`.
- `TriggerSkillByDamageReceived` (145), `TriggerSkillByDamageDealt` (49), `TriggerSkillBySkill` and `TriggerSkillByAvoid`: a skill that a hit
  starts needs the hit events of the damage path, which is a later part of M6d.
- `TargetMeProbability`, `DeleteHateOfMe`, `AddHate` and `RandomizeHate`: the hate list of the AI, which exists since M7; these four are not
  written yet.
- `ConsumeBody`: done in M7.
- `DispelByCategory` (30): the cancel-and-steal formula reads the buff lists of the effect list, which is a later part of M6d.
- `EnableCloak` (84): the cloak slot is the appearance of the character, which the port does not have.
- `EnergyDamage` (41), `FocusEnergy` (10) and `FocusSouls` (8): the charges of a character, which the port does not have.
- `ImmobileBuff` (20): the immobilised state, which the movement of M3c does not have.
- `Escape` (37), `Teleport` (16) and `Blink` (4): a character's teleport, which the port does not have.
- `GiveSp` (7): `addExpAndSp` with its level-up, which the experience part of the party leaves out.
- `Spoil` (12), `Sweeper` (4) and `Disarm` (8): the items of a monster and of a character, M9a.
- `OpenDoor` (27) and `OpenChest` (7): there are no doors, and chests are not ported.
- `SetSkill` (137), `CallSkill` (46), `TargetCancel` (43), `NevitsHourglass` (37) and `Transformation` (267, whose data `transformations/` drops):
  not reviewed for this wave; each is taken up in its own part.

## The third effect wave

The third wave is seven handlers in the same table: the cancel of a slot, the cloak, the immobilised state, and the four triggers. Its new
state is three pieces the port did not have: a notice of a physical attack's damage and of its miss, a notice of a skill that starts, and the
lookup of a skill by its id and level.

| Effect | File | What it does |
|---|---|---|
| `DispelByCategory` | `RecoveryEffects.cs` | Takes off the buffs of the `buff` slot (the buffs, the triggered buffs and the dances), or the debuffs of the `debuff` slot. Each has its own roll, and at most the datapack's `max` are taken. A buff's roll is `Formulas.CalcCancelStealEffects`: the rate, less the target's `CancelVuln` and the caster's `CancelProf`, scaled by the difference of magic level; a debuff's is the plain rate. A raid and a dead target are not touched. |
| `EnableCloak` | `BuffEffects.cs` | Sets the cloak slot of a character while the effect lasts. It starts on a character only. The flag is `Player.CloakSlotEnabled`; the packet that tells the client whether a cloak can be worn is not written. |
| `ImmobileBuff` | `BuffEffects.cs` | A buff, which sets `Creature.IsImmobilized` while it lasts. `Creature.MoveToLocation` refuses a walk while the creature `IsMovementDisabled`, which also covers the death, the stun, the root, the sleep and the paralysis. A walk under way is not stopped, as the reference does not stop it. |
| `TriggerSkillByAvoid` | `TriggerEffects.cs` | When the creature misses a physical attack, the trigger is cast on the targets its target type picks from the creature and the attacker. |
| `TriggerSkillByDamageDealt` | `TriggerEffects.cs` | When the creature's physical attack lands, the trigger is cast from the creature on the targets its type picks. The critical flag, the attacker's level, the damage, the attacker's kind and the list of weapon types all have to match. |
| `TriggerSkillByDamageReceived` | `TriggerEffects.cs` | When a physical hit lands on the creature, the trigger is cast from the creature. The `ONE` target type is refused; see below. |
| `TriggerSkillBySkill` | `TriggerEffects.cs` | When the creature starts the skill the datapack names with `castSkillId`, the trigger is cast on the targets its type picks from the caster and the target of that cast. |

How the notices reach the effects:

- `Creature` raises `DamageDealt` on the attacker and `DamageReceived` on the target (`NotifyDamage`), `AttackAvoided` on the target
  (`NotifyAttackAvoid`) and `SkillUsed` on the caster (`NotifySkillUse`). `SkillCastFlow.Start` raises the last after the cast's range check,
  before the cast starts. A trigger subscribes when its buff starts and unsubscribes when the buff ends.
- `AttackFlow.Tick` raises the damage and the reflected damage when a hit lands, and the avoid when it misses. A dead attacker or target gives
  no notice, as the reference returns before it. A skill's damage raises none, as the reference's notify is the attack's alone.
- The trigger's skill comes from `SkillTable` (`WorldRegistry.SkillTable`, registered in `AddGameWorld`). A level is built from the datapack
  the first time it is asked for, through `DatapackRegistries.Skills`, and the built skill is kept, so every caller shares one.
- A trigger's cast is `SkillCastFlow.MakeTriggerCast`. It checks that the caster is alive, that the skill is not on its reuse and that the
  skill's conditions hold; it starts the reuse of the skill when the skill has one; it takes the targets of the skill's own target type, from
  the target it was given; and it applies the effects at once. It spends no MP, waits for no cast time and sends no packet.

Differences from the reference:

- The reference runs the damage-received listeners on another thread. The port runs them on the tick that lands the hit, at once. A trigger
  casts a skill and does not attack, so it cannot start a hit of its own from inside the listener.
- `TriggerSkillByDamageReceived` with the `ONE` target type is refused when its effect is made. The reference checks that the attacker's chosen
  target is the victim, and the port does not track an attacker's target until the AI of M7.
- `allowWeapons` is checked against the attacker's `HasActiveWeapon` and `AttackType`, which the port has for a character only once M9a gives it
  a weapon. A monster has no weapon in hand, so a trigger that names a weapon never fires for one, as the reference's `getActiveWeaponItem`
  returns nothing for it.
- `attackerType` is read for `Creature`, `Playable`, `Attackable` and `Player`. Any other kind is refused when its effect is made, because the
  port's kinds are its classes, not the reference's instance types.
- A target type with no handler is refused when its effect is made. The reference logs the missing handler at each use and skips the trigger.
- The reference's check of the PvP rule of a trigger (`AltValidateTriggerSkills`) is not made; the shipped value is `False`.
- `CancelReturn` is not read, as for the other dispels: a buff that a cancel takes off is not given back.
- The reference refuses to steal a hero's or a Grand Master's skill. The port's skill does not carry those flags, so `Skill.CanBeStolen` cannot
  refuse them; the rest of the reference's rule is ported.

What is still a stub after this wave: the stubs of [The second effect wave](#the-second-effect-wave), less the seven above. Their
milestones are the ones the second wave gives, and the hate effects, `ConsumeBody` and the teleport effects, which need M7, the servitor and
the trap effects, which no milestone of PLAN.md brings yet, and the item effects, which need M9a.

## Conditions

`SkillConditions` (`src/L2.GameServer/Skills/SkillConditions.cs`) evaluates the trees that the datapack writes: `all`, `any` and `not` over the
attribute checks of a `player`, `target`, `using` and `game` element. A skill level holds when every one of its blocks holds, and an effect holds
when its attach condition and its apply condition do. The evaluation is shared with the use of an item, whose template also carries conditions
(see [items-enchant-henna.md](items-enchant-henna.md)). The checks the port evaluates are:

| Element and name | Holds when |
|---|---|
| `player canResurrect` | The target is a dead character or summon that is not resurrection-blocked and has no offer waiting. A skill with an affect range always holds. The value of the datapack decides. |
| `player canSummon` | The caster is a character with no summon out. The mount and the protection checks are not ported. |
| `player races` | The character's race is one of the comma-separated names. Kamael is read, though no Kamael character can be created. |
| `player level`, `levelrange` | The level is at least the value, or inside the `from;to` range, both ends included. |
| `player sex` | The value is 1 for a female and 0 for a male, as the reference's appearance does. |
| `player pkcount` | The character's PK count is at most the value. |
| `player ishero`, `chaotic`, `ispvpflagged`, `subclass`, `haspet` | The port has no hero, no PvP flag, no subclass and no pet, so each answers false, and the karma of the character answers `chaotic`. |
| `player flymounted`, `vehiclemounted` | The port has neither, so both answer false. |
| `player cloakstatus` | The cloak flag of the character, which the Enable Cloak effect sets. |
| `player instanceid` | Never: the port's instances have ids but no template ids, which is what the check compares. |
| `player pledgeclass`, `castle`, `clanhall`, `fort`, `siegeside` | The port has no clan, castle, clan hall, fort or siege side, so the checks that read them answer false when a value is asked for and true when "none" (zero) is asked for. |
| `player siegezone` | Only the check's "not in a siege zone" bit holds, because the port has no castle and no fort; the territory-war bits never hold. |
| `player insidezoneid` | The character is inside one of the comma-separated zones, as the zone memberships of the world say. |
| `player categorytype` | The class of the character (or the id of a monster) belongs to one of the named categories of `CategoryData.xml`. A world built without the category data answers false. |
| `player weight` | The carried weight is below the named percentage of the limit. The bonus weight penalty and the diet mode are not ported. |
| `player invsize`, `target invsize` | The carried non-quest items leave the named number of places free in the inventory's limit (80, or 100 for a dwarf). |
| `player hp`, `mp`, `cp` | The vital, as a percentage of its maximum, is at most the value (HP and MP) or at least it (CP). |
| `player transformationid`, `agathionid`, `souls`, `charges` | The port has no transformation, agathion, soul or charge, so the values are zero. |
| `player class_id_restriction`, `target class_id_restriction` | The character's class is one of the comma-separated ids. |
| `player active_skill_id`, `active_skill_id_lvl` | The character knows the skill at the named level or above. |
| `player active_effect_id`, `active_effect_id_lvl` | The effect of the named skill is on the character at the named level or above. |
| `player canescape`, `cantransform`, `canuntransform`, `cantakefort`, `cansweep`, `cancreatebase`, `cancreateoutpost`, `canrefuelairship`, `cansummonsiegegolem`, `cantakecastle`, `callpc` | The reference's answer for a character with none of its special systems: a live character can escape and transform, and the siege, base, airship, sweep and call-player checks answer false. |
| `target race` | The target's race is the value. A monster's race is its template's `race` element, and a character's is its race. |
| `target level`, `levelrange` | The level of the target is past the value, or inside the range. |
| `target playable` | The target is a character or a summon. |
| `target npcid` | The target is a monster of one of the named template ids. The reference reads the caster's chosen target instead; the port has no such target, so it reads the creature the skill is applied to. |
| `target mypartyexceptme` | The target is another character of the caster's party. |
| `using kind` | The names are weapon classes and armour classes, as the reference's `ConditionUsingItemType` reads them. A monster's attack type is one of the weapon names, and no armour name holds for it. A character's weapon is the class of the weapon in its right hand, its shield is the shield in its left hand, and its armour is read from its chest and legs as the reference reads them (a full armour is its chest; a chest and legs of different classes hold only `NONE`). |

The checks that need a system the port does not have, or that the first waves did not reach, still throw `NotSupportedException`: the abnormal
state checks (`checkabnormal`, the target's `abnormal`), the target's active skill and effect ids, the target's NPC type, the monster in a
radius, the resting, moving, running, standing and flying states, the game's night and chance, and the using slot and skill. A skill that needs
one is refused before it takes effect, and a name the registry does not know throws `InvalidDataException`. The reference's messages for a
failed check are not sent. A failed precondition refuses the cast with `Conditions`. A stat function with a condition is refused, because the
calculator would need the effector of the buff to evaluate it.

The trainers' skills that need the character's weapon (Power Strike and Mortal Blow, with their `using kind`, and Shield Stun) are cast when the
character wears the class they name. Before M9a the check of a character threw `NotSupportedException`, and the bridge counted every such cast as a
failed action; M9a's item templates made the check possible, and it is read from the worn items now. Disrupt Undead is cast on an undead monster,
and Resurrection on a dead character.

## Target handlers

`Skill.GetTargetList(caster, onlyFirst, target, groundPoint)` is the reference's `Skill.getTargetList`. It finds the handler of the skill's
target type in `TargetHandlers` and returns what the handler selects. The table holds 34 handlers, one for each target type the reference
implements (`ref:dist/game/data/scripts/handlers/skill/targets/`), from a fixed list rather than by reflection. The reference has no handler
for `AREA_UNDEAD`, `CORPSE`, `NONE` and `UNDEAD`, so a skill of one of them reaches nothing, as it does in the reference.

A handler is an `ITargetTypeHandler` that takes a `SkillTargetRequest`: the skill, the caster, whether the first target is enough, the
creature the caster targets, and the point of a ground skill. It returns the objects in the reference's order. The reference reads the
target and the ground point from the caster; the port takes them as arguments, because a caster has no target before the casting that
follows M6c. The handlers are in `src/L2.GameServer/Skills/Targets/`, grouped by family, and each file names the Java classes it ports:
`SingleTargets.cs`, `SummonTargets.cs`, `PartyTargets.cs`, `ClanTargets.cs`, `CorpseTargets.cs` and `AreaTargets.cs`.

The checks the families share are in `TargetRules.cs`: `CheckForAreaOffensiveSkills` (the reference's
`Skill.checkForAreaOffensiveSkills`), `CheckPvpSkill` (`Player.checkPvpSkill`), `AddCharacter` and `AddSummon` (the radius and the death
state), and the party and clan relations. `AreaSearch` holds the steps the three area handlers share. A summon acts for its owner, as the
reference's `Summon.asPlayer` does: its party, its clan and its player are its owner's.

What the reference reads and the port does not have yet, with the milestone that brings each:

- **Zones.** The zones of M7 are loaded (see [zones.md](zones.md)), but the area checks still pass `TargetRules.InArena` as a constant, so no
  creature stands in an arena for them yet. The peace-zone and siege
  branches are not written.
- **The PvP flag.** It comes with O1, and no player has one. Karma is the only sign of a player that a harmful skill reaches, so a harmful
  skill does not reach a player with no karma.
- **Duels, the Olympiad, events, observers and auto-play.** Not ported, so their branches are absent.
- **Alliances and command channels.** Not ported. A clan is the `ClanId` of a player, and a command channel is the caster's party.
- **The Ctrl key.** A skill request carries no Ctrl flag, so a harmful skill does not reach a party member, which the reference allows with
  Ctrl held.
- **Doors, chests, artefacts and flag poles.** None exists. `HOLY` and `UNLOCKABLE` select nothing, and `FLAGPOLE` selects the target a
  player names.
- **Geodata.** The line-of-sight check (`GeoEngine.canSeeTarget`) is not ported, so every creature in range is visible, as in the
  no-geodata mode of M3c.
- **Messages.** The reference sends the caster a system message when the target is wrong. The port has no system-message layer and sends
  none.
- **Summons.** `Player.Summon` holds the servitor a summon skill makes (M10a); a pet comes with M10b. The servitor target handler selects it, and
  the tests that need a summon with no template give their own (`TestServitor` and `TestPet`).
- **Monsters and guards.** The `Monster` and `Guard` classes exist since M7, both `Attackable`. The handlers still take every attackable NPC
  as a monster, through `IsAttackable`, as they did before M7.
- **Corpse age.** The reference's `isOldCorpse` check, which stops an HP-draining skill on a corpse that is too old, needs the decay timer,
  which M7 has (`Attackable.DecayTick`). The check itself is not in `CorpseMob` yet.
- **NPC clans.** A template's clans are read from its `ai/clanList` as names. The clan `ALL` is every clan, as the reference reads it. The
  reference maps names to ids; the port compares names, which gives the same answers.

Three things of the reference the port does not copy:

- `Skill.getTargetList` drops the players from a monster's result, but only when that result is a `LinkedList`, and no handler returns one.
  The filter never runs in the reference, so the port has none.
- The servitor check of `CorpseMob` (a summon skill on a servitor) cannot apply, because the handler refuses every target that is not an
  attackable, and a servitor is not one. The port leaves it out.
- The `CharComparator` of `AreaFriendly` is never used, so it is not ported.

One case is not reproduced: for a monster caster with no cast range and the first-only request, the reference's `AREA_FRIENDLY` returns the
target before it fails on the caster's player, and the port returns nothing.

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

- **Casting and its gaps.** The casting is in place, and its gaps are listed under [Casting](#casting). `Creature.IsCastingNow` is true from
  the start of a cast until it lands or is broken.
- **Party-scoped affect scope.** `PARTY` is resolved by `PartyScope` (M6b, see [party.md](party.md)). The reference declares `PARTY_PLEDGE`
  and reads it nowhere, so the port has no code for it. The target type `PARTY_CLAN` covers what the name suggests: the caster's party and
  clan in range.
- **Effect handlers.** The first three waves are in, with the M7 wave, the M10a `Summon` and the M9b restorations; the other 105 are stubs until their
  waves, listed under [The third effect wave](#the-third-effect-wave).
- **Conditions.** The checks in [Conditions](#conditions) are evaluated, and the rest throw `NotSupportedException`; the rest are listed there.
- **Channelling.** The fields are read (`ChannelingSkillId` and the tick times), and the operate types CA1 and CA5 are channelling. A cast of a
  channelled skill is refused with `NotSupportedException` until the loop that casts it on each tick is ported.
- **Enchanting** (the books, the success rates, the reset) is M9b. The route and the step of a level are read; the enchant functions
  (`enchant`, `enchanthp`) throw `NotSupportedException` until M9b.
- **Skill trees and the hero, Grand Master and clan flags.** The trees of the special categories are not read by the port yet, so those flags
  are not on `Skill`.
- **Packets.** The buff icons, the abnormal status update and the system messages are not sent. Nothing reaches the client from the list yet.
- **The visual effects** of an abnormal state, the short buff, and the subclass-change stay are not ported.
- **Protection against a skill** (the reference's `isInvulAgainst`). The per-creature map of protected skills is not ported. The effects that
  fill it are not in the first wave.
- **The skill's own functions.** A func written in a skill's own block is refused at load (M4, see [data-layer.md](data-layer.md)), so no
  skill carries one.

## Tests

`L2.GameServer.Tests` holds the enumeration and name tests (`SkillEnumsTests`), the `Skill` tests, the settings tests, the catalogue and
the stat-function tests, and the effect-list tests, which step the world's tick and check each rule above. The target tests are in
`Skills/Targets/`: `TargetHandlersTests` checks the table against the 38 target types, `TargetRulesTests` the shared checks, and the four
family files place players, summons and monsters in a world and check the objects each handler selects. `Actors/NpcClanTests` checks the
clans of the templates. `L2.Integration.Tests` builds every level of the trimmed datapack into a `Skill` with no handler loaded, and reads
the shipped `Player.ini`. Without the database the solution passes 1032 tests and skips the 22 that need it. With `L2_TEST_MYSQL` set to the
local MariaDB, all 1054 pass; those tests create and drop their own `l2test_` schemas.

The first wave adds 62 tests to `L2.GameServer.Tests` (622 in all): `Effects/EffectHandlersTests` (the table, and the stubs' refusal),
`HealEffectTests`, `DamageEffectTests`, `ControlEffectTests` and `RecoveryEffectTests`, one file for each family of the wave;
`Skills/SkillCastFlowTests` (the start, the refusals, the time and the reuse, the landing, the breaking, the shots and the toggle),
`Skills/SkillConditionTests` (the four checks and the trees) and `Skills/PartyBuffTests`, which is the M6 exit criterion of the party buff.
The second wave adds 33 more: `HealEffectTests`, `DamageEffectTests` and `ControlEffectTests` gain the families of the wave,
`Effects/StatEffectTests` covers the maximum HP and CP and the attack trait, and `RecoveryEffectTests` the two dispels. Two tests of the
skill engine had `Paralyze` as their stub, which the second wave makes a handler, so they use `GetAgro` now.
`Integration`'s `DatapackRegistryTests` asserts the stub count, 119. The effects that roll are tested by their direction and their relation:
the magic failure of the rules is switched off in the damage tests, because it is a roll of its own.

The third wave adds 19 tests to `L2.GameServer.Tests` (674 in all). `Effects/TriggerEffectTests` has 11: each trigger's chance, critical and
weapon checks, its target, its reuse and its removal, and two that go through `AttackFlow.Tick`, which lands a hit and a miss from a
`PendingHit`, so the notices come from the attack path and not from a call of the test. `Effects/CancelAndStateEffectTests` has 8: the two
cancels and the slots they read, the cloak of a character and not of a monster, the immobilised state and the movement it refuses, and a dead
creature that does not walk. The counts `EffectHandlersTests` and `DatapackRegistryTests` assert are 53 handlers and 112 stubs. The triggers
roll their chance; the tests keep the default of one hundred, which passes every roll, so their outcome does not depend on the random draw.

M9b adds the two restorations that give an item (`Restoration` and `RestorationRandom`), which brings the handlers to 60 and the stubs to 105,
and `Effects/ItemEffectTests` covers them. The condition checks the item use needed are covered by `Items/ItemConditionsTests`; the counts
`EffectHandlersTests` and `DatapackRegistryTests` now assert 60 handlers and 105 stubs.
