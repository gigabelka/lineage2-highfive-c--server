# AI and the sandbox

This page covers M7 apart from the zones (see [zones.md](zones.md)): the intelligence of a monster, the monsters' classes, the hate list and
the clan's help, the death and the drop, the corpse, the four effects that the aggro and the corpse need, and the sandbox's on-demand spawn. The
reference's code is `ref:java/.../ai/` (`AbstractAI`, `CreatureAI`, `AttackableAI`, `Intention`), `ref:java/.../entity/actor/Attackable.java`,
the monsters in `ref:java/.../entity/actor/instance/`, and `ref:java/.../taskmanagers/AttackableThinkTaskManager.java`. Where the port differs,
the difference is listed below.

## The intelligence

`src/L2.GameServer/AI/` holds three levels, as the reference does.

- **`AbstractAi`** holds the creature the intelligence controls, its intention (`Intention`: `Idle`, `Active`, `Attack`, `Cast`) and its
  target. It asks the creature to walk (`MoveTo`, `MoveToPawn`). The port has no thread per creature: the owner calls `Think`.
- **`CreatureAi`** runs the thinking of each intention through a hook (`ThinkActive`, `ThinkAttack`, `ThinkCast`), and asks the attack flow and
  the cast flow for the blows and the skills (`Strike`, `Cast`).
- **`AttackableAi`** is the intelligence of a monster. Its thinking is described below.

`AttackableTaskManager` thinks for every live attackable once a second, as the reference's think task does, and removes a corpse when its time
has passed. A monster joins the task when it is spawned and leaves it when it leaves the world. The thinking runs only for a monster whose region
is active, as the reference's `areNeighborsActive` check does.

### The intentions

- **Idle.** Nothing to do. A monster that is idle wakes when a character is visible to it, which is the reference's rule
  (`shouldPromoteIdleToActive`) for the players in the regions around it. The reference also wakes a monster that is more than twice
  `MaxDriftRange` from its spawn; the port does not.
- **Active.** The monster watches. It adds to its hate list each character it may attack that it sees (`IsAggressiveTowards`), with the hate
  of zero, which is one. It attacks the most hated one when the hate is above its global aggro. Its global aggro is negative for a few thinks
  after it spawns (four to eight, as the reference's default), so a new monster waits before it attacks. Without a target, a monster that has
  drifted more than `MaxDriftRange` (300 units, `NPC.ini`) from its spawn, and has no target, walks back to it.
- **Attack.** The monster chooses the most hated target and drops the hate of a dead one. A fight that has lasted two minutes (1200 game ticks
  from the last hit or the last decision) ends: the monster becomes `Active`, forgets its hate list, and goes back to its spawn when it is in the
  shared world. Otherwise it may use an offensive skill (below), and it chases the target to its attack range, or it strikes it.
- **Cast.** The cast is run by the cast task of the skill flow, so the intention has nothing to do.

### Who a monster sees

A character is seen within the monster's `aggroRange`, in three dimensions, and only by an aggressive monster (`isAggressive`). An NPC is
never seen. A guard sees nothing: the characters it is allowed to attack have karma, which is not ported, and the monsters it may attack are
the aggressive ones when `GuardAttackAggroMob` is on. A character that is in a peace zone which is also a no-PvP zone is not seen when
`AltMobAgroInPeaceZone` is off; the shipped value is on.

### The hate list

`AggroList` keeps, for each creature, the damage it has dealt and its hate. Both saturate at the reference's limit. A creature that is dead,
or out of the world, or out of the regions around the monster, has no hate for now and keeps its entry. The most hated creature is the one with
the most hate, and a tie keeps the one added first.

`Attackable.AddDamageHate` adds hate for an aggro value, which is one when it is zero. A creature that hits the monster is added to the list
with one hate (`OnAttacked`), and the monster fights it. The hit is noticed in `Creature.ReduceCurrentHp`, which calls the monster's hook before
it dies of the damage, so a skill's damage counts as well as a blow.

### The clan's help

When a creature hits a monster, each monster of its clan within the template's `clanHelpRange` (plus the monster's collision) answers the
fight, if all of these hold: it is alive; it is no more than 600 units higher or lower; it was spawned at least seven seconds ago (70 ticks);
it is idle or active; and the clans share one of their names (the clan `ALL` is every clan). A character is then given to it as an aggression of
one. A monster that attacked is given as the hate the attacked monster has for it.

### Death, drop and corpse

When a monster dies its hate list and its attackers are forgotten, its corpse gets a decay tick of `DefaultCorpseTime` seconds (seven, from
`NPC.ini`), and its drop is rolled. The roll is `NpcDropTable`: each group of the template's `dropLists` gives at most one of its items, by the
chance of the group and then the chance of the item, and each item outside a group drops by its own chance; the count is between the item's
minimum and maximum. The result is raised as `Attackable.Dropped`, and then given to the killer as the automatic looting settings of `Player.ini`
decide, or laid on the ground near the corpse as an item the character picks up (`Attackable.GiveDrops`, `GroundItem`; see
[visibility.md](visibility.md#items-on-the-ground)). The ground item is removed after `AutoDestroyDroppedItemAfter` seconds of `General.ini`.
`AttackableTaskManager` removes the corpse once its tick has passed, within a second.

### The monsters' classes

`Monster` is the ordinary monster; `RaidBoss` and `GrandBoss` are monsters whose template is of that type (the raid flag is on for both, so
the raid multipliers of the formulas apply); `Guard` is an attackable. All are `Attackable`, which is an `Npc`. The class follows the template's
`type`, and the sandbox spawns these four. Folk, defenders and siege guards are not spawned.

## The effects of the aggro and the corpse

Four effects that the M6d waves left as stubs are in `Effects/Handlers/AggroEffects.cs`.

- **`GetAgro`** makes the monster the skill reaches attack the caster, and its clan within the help range, with the aggro value the reference
  gives (200) and one damage.
- **`DeleteHate`** clears the hate list of the monster, makes it walk as at rest, and sends it back to watching for a target.
- **`ConsumeBody`** removes the corpse of a monster. A skill with a start effect removes it when its cast has run, after its hit and cool times;
  any other removes it at once. The reference scales the cast time by the caster's attack speed, which the port does not yet.
- **`TargetMe`** locks the target of a character on the caster while the effect lasts. The port has no target of a character yet, so the lock
  is kept on the character and nothing reads it.

The stub count of the effect registry falls from 112 to 108. The hate effects `AddHate`, `RandomizeHate`, `DeleteHateOfMe` and
`TargetMeProbability` are still stubs.

## The sandbox's spawn

`SandboxSpawner` (`src/L2.GameServer/Sandbox/`) spawns a monster from its template at a point and in an instance, on demand. It sets the
point the monster returns to and the tick it was spawned at, rolls its delay before it attacks, and puts it in the world. The template's type
picks the class, and an id the datapack does not have is refused with an `ArgumentException`; a type the sandbox does not spawn is refused with a
`NotSupportedException`. A monster spawned in an instance is not seen from the shared world and sees only its own instance, because the world
filters the visible objects by instance. The sandbox has no spawn data: nothing appears until it is asked, as PLAN.md requires.

The spawner is registered in the world's service collection since M12a: the bridge and the administrative `//spawn` commands are its callers, and the
object ids come from the host's allocator. `Sandbox.ini`'s roster limits an administrative spawn, not the bridge, as [administration.md](administration.md)
records.

## Settings

`AiSettings` reads `NPC.ini` (`src/L2.GameServer/AI/AiSettings.cs`): `AltMobAgroInPeaceZone`, `MaxDriftRange`,
`AttackablesCampPlayerCorpses`, `GuardAttackAggroMob` and `DefaultCorpseTime`. The other keys of `NPC.ini` that the reference reads for the AI are
not read yet (see below).

## Differences from the reference

- **Thinking is a task.** The reference runs one thread-pool task per monster state; the port runs one task for all attackables, once a second.
- **The hate list is locked.** The reference keeps it in a `ConcurrentHashMap`. The port's `AggroList` takes one lock for every member, because the
  thinking and the attacks that land on a monster run on different threads of the scheduler. Without the lock, a thinking failed with
  `Collection was modified` in the M10a smoke test; `AggroListTests` reproduces it.
- **Promotion.** The idle-to-active promotion does not wake a monster that is far from its spawn, as the reference's second condition does.
- **Attack timeout.** A fight that times out sends the monster home when it is in the shared world. The reference sends it home only when it
  was in combat or no player is visible; the timeout runs while the monster is in combat, so the port's rule is the reference's first case.
- **Corpses.** A corpse decays within a second of its tick, because the decay runs with the think, and not on its own schedule.
- **Drops.** The reference's rates, its level-gap rule and its occurrence limit are not ported. The roll is the datapack's chance, and the shipped
  rates are one. The drop needs the experience of a character for the level gap, which the port does not give yet. The drop's protection, the reference's
  one-item-per-point rule of `MultipleItemDrop` and the `AutoLootItemIds` list are not ported either; the item goes to the killer or to the ground as
  [visibility.md](visibility.md#items-on-the-ground) describes.

## What is not here

- The geodata line of sight: every straight line is passable, and every creature is in sight that is in range.
- The fleeing of a monster at low HP (the reference's `flee`), and the reference's `Intention` states of rest, follow, pick up and interact, and
  its `Action` enum. The skill-scope bucketing of a template (`AISkillScope`, which the reference fills from each skill's kind) is replaced by one
  list of the template's offensive skills.
- The monsters that step aside from each other, the archers' retreat, the chaos of the raid bosses, the suicide skills, the heal and resurrection
  skills of the monsters (the `HEAL`, `RES` and `BUFF` scopes), and the choice between a short and a long range skill, which is one list here.
- The aggro distance check (`AggroDistanceCheckEnabled`, off in the shipped configuration), the random walk, the minion leash, and the leader's
  rules for minions. Minions are spawned by the spawn data, which is not ported.
- The `MaxAggroRange` cap of the aggro range, and `RaidChaosTime`, which the reference reads and the port does not.
- The rewards of a kill: the experience and the skill points of the killer and its party. The party's split exists (M6b), and the characters'
  experience is not ported.
- The spoil and the sweeping of a corpse.
- The packets that show a monster's movement, attack and death to the client. The client layer is not written.
- The `SummonAI` (`src/L2.GameServer/AI/SummonAi.cs`) is the servitor's intelligence: it follows its owner, and fights the target it is commanded to,
  as [pets-and-summons.md](pets-and-summons.md) describes, with the summon task (`Summons/SummonTaskManager.cs`) running it once per game tick. The `PlayerAI` exists from M8, for a character with no client: `PlayerAi` walks to its attack target, strikes it again each time its attack ends, and gives the attack up when the target is gone. The reference's other character intentions (follow, pick up, interact, rest) are not ported.

## Licensing

The reference files this page follows carry the MIT header: `AttackableAI.java`, `AbstractAI.java`, `CreatureAI.java`, `Intention.java`,
`Attackable.java`, `AggroInfo.java`, `NpcTemplate.java`, `Creature.java`, the monster classes `Monster`, `RaidBoss`, `GrandBoss` and `Guard`,
`AttackableThinkTaskManager.java`, `DecayTaskManager.java`, `NpcConfig.java` and `Spawn.java`. Two do not: the effect `DeleteHate.java`, which
`AggroEffects.cs` follows, and `AttackStanceTaskManager.java`, which the M5 attack flow follows, carry the GNU General Public License header. See
PLAN.md, *Licensing*, for the open decision.
