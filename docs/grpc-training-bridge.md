# The gRPC training bridge

This page is the bridge's documentation for M8 and the item part of M9a: the contract the port serves, what each call does, where the port differs from the
reference and why. The second half, the behaviours the trainer depends on and the full contract, comes with M11.

The bridge lets an external trainer drive characters in the game world without a client. It is the `L2.GameServer.Rl` project, the only project that
references `Grpc.*`. The contract is `proto/l2env.proto`, a verbatim copy of the reference's `rl/proto/l2env.proto`, compiled at build time by
`Grpc.Tools` (client and server stubs).

## Where it listens

The bridge serves HTTP/2 without TLS (h2c) on the address and port of `config/Custom/RlBridge.ini`. The shipped file has `Enabled = True`, `BindAddress =
127.0.0.1` and `Port = 50051`, the reference's values.

- **Loopback only.** The service has no authentication. A `BindAddress` that is not a loopback address disables the bridge with an error in the log.
- **Start-up never fails because of the bridge.** A port that is taken, or an address that cannot be bound, is logged and the bridge stays off; the
  server goes on. The world starts either way.
- **Order.** The host starts the bridge after the world and the client listener, and stops it before them, so the agents are saved while the database is
  up.

The bridge runs in the game half, so `--role login` does not start it.

## The contract

All eleven calls and all seven action cases of the proto are carried out. None is declared unsupported since M9a. The test `ContractCoverageTests` reads
the generated descriptors and fails if a case is in neither list or in both.

| Call | What the port does |
|---|---|
| `Ping` | The server time, the version `1.0` and the number of agents. |
| `CreateAgent` | Creates the character under the agent account, or loads it by name, raises it to the level, teaches its class skills, hands out its items, and puts it in the world. Answers the first observation. See [Agents](#agents). |
| `RemoveAgent` | Saves the character, its items included, and takes it out of the world. An empty list removes every agent. |
| `CreateInstance` | A dynamic instance with its exit point, PvP flag stored. |
| `DestroyInstance` | Moves the occupants to the exit, decays the instance's monsters, and returns the agents to their home points. Answers `0` for an unknown instance. |
| `SpawnNpc` | Spawns a monster of the datapack in the world or in an instance. An aggro target attacks at once. Answers `0` when the spawn is refused. |
| `DespawnNpc` | Removes monsters the bridge spawned. A monster of the world is not touched. |
| `Reset` | See [Reset](#reset). An empty list resets every agent. |
| `Step` | Applies the batch of actions, waits the tick, and answers with every agent's observation and the events collected. See [Step](#step). |
| `Stats` | The free object ids, the objects in the world, the agents, and the monsters the bridge tracks. |
| `FormParty` | One party, the first agent leading. Fewer than two known agents form none. An empty list names none. |

The actions:

| Action | What the port does |
|---|---|
| `NoOp` | Accepted, does nothing. |
| `MoveTo`, `MoveRelative` | Give up the attack and walk. A walk the movement refuses (a root, a stun, a death) is refused. |
| `Attack` | The agent walks into reach of the target and strikes again each time its attack ends, until the target is dead or gone. Its automatic shots are used first. |
| `UseSkill` | Casts a skill the agent knows at a target in its instance, or on itself when the target is zero. A skill that spends an item takes it from the agent's inventory when the cast starts, and the reagent is topped up first (see below). A request made while another cast is under way is refused and counted in `actions_failed`, but the skill is kept: it starts when the running cast lands, as the reference's queued skill does. A cast that lands on a monster sends the servitor after it. |
| `Stop` | Gives up the attack and the cast, stops the walk. |
| `EquipItem` | Puts on the first carried item of the id. An item the agent does not carry, or one that cannot be worn, is refused and counted in `actions_failed`. |

## Observations

The observation of an agent holds its vitals, position, heading, target and movement state, its effects with their remaining time, its active and toggle
skills with their reuse delays, the neighbours within `ObservationRadius` (at most `MaxNeighbors`, nearest first), its items, the worn weapon's id, and
`actions_failed` since the last reset.

The items are every item the agent carries, with the count, the paperdoll slot (`-1` when the item is only carried) and the enchant level. A passive skill
is not listed among the effects, as the reference does not list its passives; the weight and grade penalties and the armour sets' skills are passives.

A neighbour is `agent`, `player`, `monster` or `npc`. A monster reports its aggro list (hate and damage per attacker), whether it is stunned and whether
it is rooted.

The servitor fields are the summon of the agent when one is out, and zero while none is (`docs/pets-and-summons.md`).

## Events

The events are the damage of a physical attack that landed, and a death. Each agent gets an event once when it is the attacker and once when it is the
target, and never twice for one event.

- The port reports the damage of **physical attacks** only, and so does the reference. Its `ON_CREATURE_DAMAGE_RECEIVED` notice, which its bridge's
  event collector listens to, is raised by `notifyDamageReceived`, and that is called on the attack path alone (`Creature.java`). The damage of a
  skill's effects, such as a magical damage or a damage over time, is therefore not an event on either server, and the trainer's damage reward, which
  reads the events, does not count it. This is parity to keep, not a gap.
- The notices are raised on the tick that lands the hit, so an event can reach the trainer one tick after the action that caused it.
- A death carries its killer when the damage that caused it is known.

## Agents

An agent is an ordinary character under the account `AgentAccount` (`rl_agents` by default). Its name is unique on the server.

- **Creation.** The character is created with the port's own character creation and its starting values, and loaded by name on later calls. A name taken
  by a character of another account is refused with `InvalidArgument`; only the agent account is searched for an existing agent.
- **Asking twice.** An agent that is already in the world is returned as it is. A call does not move it to another instance, so to move an agent the
  trainer removes it first and creates it again, as the reference's trainer does.
- **Level.** The level is raised to the request's level and never lowered. The experience is set to the level's amount and the vitals are full.
- **Skills.** The class skills of the class and its parents are taught at the highest level the character's level allows: the ones the tree gives as
  `autoGet` and the ones a trainer teaches (`learnedByNpc`), as the reference does for an agent (`ClassSkillLearning.LearnClassSkills`). The learned
  skills are kept in `character_skills` with the character, so a later load restores them; the automatic skills of the tree are also given at the load
  itself (`CharacterLoader`), as the reference's `rewardSkills` does. Skills learned on level-up are not taught yet. An agent is made of any class of the datapack, a second profession included; a client's creation keeps the base classes.
- **Items.** A request's items are checked first: one that the datapack does not hold is refused with `InvalidArgument`, and nothing is created. When the
  character is created, each granted item is added with its count, and the ones asked to be worn are put on. The consumables and the automatic shots are
  kept on the agent, to be topped up on every load and reset (see [Reset](#reset)).
- **Removal.** The character's place, vitals and items are saved; the row stays, so the same name loads the same character again with its items.

## Step

`Step` applies the actions, waits `tick_ms` (or `DefaultTickMs` when the request gives none), and then collects. Each action is applied to its agent in
order; an action for an agent that does not exist is skipped. The actions are applied before the tick; the world runs during the wait, on its own threads.

An accepted action is not an action that has finished. A move or an attack that is accepted is carried out over the following ticks. An attack that a
peace zone refuses later is not reported to the trainer; the port's peace rule is the zone rule of M7.

`Step` is global: it collects the observations and drains the events of **every** registered agent. Two trainers on one server steal each other's events,
which is the reference's limit too (see TRAINING.md, 2.8).

## Reset

`Reset` takes the named agents, or every agent when the list is empty. For each agent it:

1. revives it, if dead, with full vitals;
2. strips its effects: only the debuffs with `keep_buffs`, every effect that does not last through a death otherwise;
3. tops its consumables up to their counts, and turns its automatic shots on again, charging the first one;
4. clears its skill reuse delays, so every skill is ready;
5. restores its vitals to the maxima;
6. clears its queued events and its `actions_failed` counter;
7. moves it to its home point in its instance, or in the shared world when that instance no longer exists, scattered by `HomeScatter`.

`Reset` does not touch the monsters. A dead agent has lost its buffs already, so `keep_buffs` has nothing to keep for it.

## Monsters and the leak counters

A monster spawned by the bridge is tracked by its object id until it is despawned or leaves the world. A monster whose corpse has decayed leaves the world on
its own; the bridge drops it from the tracking at the next count, so `tracked_npcs` is the number of monsters the bridge spawned that are in the world. The
reference keeps such monsters in its table, which grows with every episode; the port does not.

`world_objects` counts every object in the world, so after an episode is destroyed and its monsters are despawned, it returns to what it was before the
episode, plus the agents that are still in the world. The episode test checks this.

## Threads

A call that touches the world is run on the scheduler's instant pool, not on the thread that received it, as the reference's `ThreadPool.execute` does.
The world's own tasks (movement, casts, the hits, the monsters' thinking, the characters' thinking) run on the scheduler's pools too, so the world is not one
serial thread. The port's creatures keep their state under the same rules as the rest of the game half: a race between a bridge call and a tick is
possible and is the known risk of the threading model. Serialising the world is a candidate for M13.

## Where the port differs from the reference

- **No teleport completion.** The reference's teleport waits for the client's appearing packet, so a clientless agent needs the hook the bridge calls
  (`teleport completion`). The port's teleport is immediate, so the fix is not needed; the bridge's `TeleportHome` puts the agent in place in one step.
- **`forceUse` is accepted and ignored.** The skill flow of the port has no force flag; the cast checks are the same for every cast.
- **The reagent of a skill is topped up before the cast.** An agent that lacks the item a skill spends (the Spirit Ore of Summon Kat the Cat) is given
  it first, as the reference does, because agents train for hours and nobody buys them supplies. The item is then spent by the cast like any other.
- **Grants add to the starting equipment.** The reference replaces the class's starting kit when a request names items; the port's creation has already
  given the kit, so the granted items are added to it and the ones worn take their slots.
- **The first automatic shot is spent at creation and at every reset**, as the reference's recharge does. The count a charge takes is the weapon's
  datapack count (`soulshots`, `spiritshots`), which the reference's handler is the source for.
- **Agent lookup is by the agent account** (see [Agents](#agents)).
- **`actions_failed` counts refusals the port can see**: a dead character, a target that is missing, dead or in another instance, a skill that is unknown or
  in its reuse delay, a skill that cannot be cast, an item the agent does not carry or cannot wear, and a walk the movement refuses. A walk or attack that
  is postponed by the character's own state is not a refusal, as in the reference.

## Verified by

- `ContractCoverageTests` (`L2.GameServer.Rl.Tests`): every call and every action case of the proto is carried out, and none is declared unsupported; the
  configuration keys and defaults.
- `BridgeEpisodeTests`: the M8 exit criterion through gRPC on loopback. An instance at the trainer's default coordinates (Timak Outpost, 72300 / 81100 /
  -3474), four agents in it, their party, the seven monsters of the roster spawned with an aggro target each, 150 steps of attacks and moves, an equip
  action counted as failed, a reset that keeps the monsters, a second fight after the reset, the despawn and the destruction of the instance, and a second
  episode with the same agents in a new instance. The attacks reach the wire as damage events; the counts agree; the world does not grow.
- `BridgeSkillTests`: a skill cast at a monster in reach puts the skill into its reuse delay, which the observation shows.
- `BridgeItemTests`: an agent granted items comes up with the sword worn, the automatic shots and the arrows carried, and their slots; an equip action
  puts on a carried item and counts an item not carried as failed; the first attack of an armed agent spends an automatic shot; a reset tops the arrows up;
  the grade penalty skill of a sword above the expertise is a passive of the character and is not listed; the weight penalty of a load over the limit is
  the top level; a complete armour set gives its skills, and loses the shield's when the shield comes off.
- `BridgeContractTests`: `Ping`; unknown ids answered with zero; a party needs two known agents and an empty list names none; a grant of an item the datapack
  does not hold is `InvalidArgument`; an empty name is `InvalidArgument`.
- `BridgeStartupTests`: an address that is not loopback leaves the bridge off, a taken port leaves it off, and the world runs in both cases.
- `PaperdollEquipTests`, `ItemContainerTests`, `PlayerItemsTests`, `ArmorSetRulesTests` (`L2.GameServer.Tests`): the paperdoll rules, the stacks and the
  weights, the shots, the arrows, the worn functions, the penalty levels, and the armour set's completeness.

These tests run on the datapack in `data/` and a fake character store, so they need no database. The database tests of the solution are skipped without
`L2_TEST_MYSQL` and were not run for this milestone; the MySQL write of the items (`SaveItems`) is among them.

## Not yet

- The trainer's `smoke_test` runs unchanged against the bridge and kills monsters (M10a, see [pets-and-summons.md](pets-and-summons.md)). The
  `arena_loop` and a one-iteration `train_ppo` run run unchanged too (M11): the loop kills 15 monsters in 3.1 minutes with `world_objects=5`,
  `agents=4` and `tracked_npcs=1`, and the PPO run fills its batch and closes with `agents=0`, `tracked_npcs=0` and `world_objects=0`. The summon path is
  also run through the wire by `BridgeSummonTests`.
- The parity test with the Java oracle is `tools/parity/`: the exact scene passes 68 checks and the statistical scene over 100 fights passes
  (damage per hit 1.88 % apart, ticks to kill within twice the standard error of the difference). The oracle setup and the four defects the
  harness found are in [bridge-porting-notes.md](bridge-porting-notes.md#parity-with-the-java-oracle) and
  [tools/parity/README.md](../tools/parity/README.md).
- **A name prefix that already exists in the database loads that character**, with its class, level and items as stored. The restored copy of the
  reference database holds characters of earlier experiments, under the trainer's own default prefixes (`Hf0926r`, `HfArena2`); a run that uses them
  measures the old character, not the requested profile (one held a third-class id and no gear). Use a new prefix for an experiment, as `party_profile.py`
  says.
- The enchant functions of the items and the enchant skills wait for M9b.
- The servitor is regenerated with its owner since M11, through the world's regeneration task (see [combat-and-formulas.md](combat-and-formulas.md#regeneration)). A resurrection offer to an agent is accepted by the bridge, as the healers of the trainer need.
- The contract's remaining behaviours that the trainer depends on are documented with M11.
