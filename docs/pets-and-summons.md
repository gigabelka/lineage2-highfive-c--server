# Pets and summons

This page covers M10a: the servitor, the summon that a skill makes beside its caster. The pets (M10b) are not started. The reference's
code is `ref:java/.../entity/actor/Summon.java`, `ref:java/.../entity/actor/instance/Servitor.java`, `ref:java/.../ai/SummonAI.java`,
`ref:java/.../data/sql/CharSummonTable.java` and the Summon effect `ref:dist/game/data/scripts/handlers/skill/effects/Summon.java`. Where
the code and the reference's documentation disagree, the code is followed.

The servitor is what the trainer's mage needs: Summon Kat the Cat (skill 1111, level 4) is cast, the cat fights beside the mage, the
mage heals it with Servitor Heal (1127) and recharges it with Servitor Recharge (1126), and the bridge reports it in the observation.

## The summon

A character summons through its skill. The skill's `Summon` effect (`src/L2.GameServer/Effects/Handlers/SummonEffects.cs`) makes the
servitor when the caster has no summon out. Its parameters are the template of the servitor (`npcId`), its life time (`lifeTime`, in
seconds, an hour by default), the item it takes from its owner at each interval (`consumeItemId`, `consumeItemCount`,
`consumeItemInterval`, four minutes by default) and the share of the owner's experience from a kill (`expMultiplier`, one by default).

- **The skill spends its reagent.** Summon Kat the Cat names the Spirit Ore it spends (`itemConsumeId` 3031, `itemConsumeCount` 2 at
  level 4). `SkillCastFlow.Start` checks that the caster holds the count and refuses the cast with `SkillCastRefusal.ItemMissing` when it does
  not; a refused cast starts no reuse and spends nothing. A cast that starts takes the count from the inventory before its reuse is set. A
  creature with no inventory spends nothing, as the reference's check reads it.
- **Only one summon.** `Player.Summon` holds the one summon out. The effect does nothing when the caster has one, and the condition
  `canSummon` of the skill reads the same field.
- **Placement.** The servitor is placed within a hundred units each way of its owner, as the reference's constructor places it. The
  brief speaks of "summon points"; the reference has no such term, so this is the point the port means: the place beside the owner. The
  port has no geodata, so the point is not checked for walls.
- **Vitals and life time.** The servitor is made with its HP and MP full and its life time at the value of the effect. The servitor's level
  is the level of its template (37 for Kat the Cat).

## The servitor

`Servitor` (`src/L2.GameServer/Actors/Servitor.cs`) is a `Summon`, which is a `Playable` with an owner. It is made from an NPC template of
type `Pet` (the datapack's `stats/npcs` has 851 of them). Its life time is counted down by the summon task, and it leaves when the time has run out.

- **The item at each interval.** A servitor whose effect names an item takes that count from its owner at each interval. Kat the Cat
  takes nothing at level 4 (its interval count is zero); from level 6 it takes one Spirit Ore every four minutes. When the owner has not the
  item, the servitor leaves.
- **Death.** A dead servitor stays on the ground as a corpse, with its intelligence stopped, until the corpse decays after the time a
  monster's corpse takes. Then it leaves the world and the owner may summon again. Until it has decayed, the observation still reports it, with
  zero HP.
- **Experience share.** In a party, the member's share of the experience is scaled by its servitor's `expMultiplier`, as the reference's
  `Party` does (`PartyRewards.SplitExpAndSp`). A member with no servitor has the multiplier one.
- **Race.** A servitor's race is the race of its template, which a race condition reads.

## The intelligence

`SummonAi` (`src/L2.GameServer/AI/SummonAi.cs`) has two states. Without a commanded attack it follows its owner: when the owner is further
off than a distance drawn between 50 and 100 units, it walks back to it. With a commanded attack it fights the target the way a character
fights, through the same `CreatureAi.FightTarget` as `PlayerAi`, and when the target is dead or has left the instance it goes back to
following.

The bridge commands the attack. The reference's `ActionExecutor` sends the servitor after what is attacking the agent, or else after the
monster the cast or the attack aims at, and only when `canAttack` holds. `Summon.CanAttack` refuses a dead summon, a dead target, the owner,
a target in another instance and a target in a peace zone; the port does not check the reference's pet-level gap, the Olympiad and the siege
rules.

## The tick

`SummonTaskManager` (`src/L2.GameServer/Summons/SummonTaskManager.cs`) runs once per game tick over the characters in the world. A living
servitor spends one tick of its life and of its item interval and then thinks; a servitor whose time has run out, or whose owner has no item
for the next interval, is taken out of the world with `UnSummon`. A dead summon's corpse is removed when its decay tick has come. The task
finds the summons through their owners, so a character that leaves the world takes its summon with it and nothing runs for it.

The reference counts a servitor's life down every five seconds; the port counts it every game tick, which is a tenth of a second, so the life
is exact to the tick rather than to the five seconds.

## Following the owner through the world

`WorldRegistry` moves a summon with its owner in three places. A character that leaves the world (`Decay`) takes its spawned summon with it,
and the summon keeps its reference so that the character's save can store it. A teleport of the character (`Teleport`) moves the summon to a
point beside the character in the new instance, and a change of instance (`SetInstanceId`) changes the summon's instance too. The bridge's
`Reset` teleports the agents home, so the servitor comes home with its mage.

## Persistence

The servitor is stored in `character_summons` (ownerId, summonSkillId, curHp, curMp, time), with `time` the life time left in milliseconds.
The store keeps one row per character.

- **Saving.** `CharacterLoader.Save` writes the row when the character leaves the world, if the servitor is alive and has time left. A dead
  servitor, or none, removes the row. The row is written with the servitor's HP and MP and its time at that moment.
- **Restoring.** `CharacterLoader.RestoreSummon` brings the servitor back when a client enters the world (`GameClient.EnterWorld`). It finds
  the skill by the stored id at the level the character knows; a servitor whose skill the character does not know, or whose template the
  datapack does not hold, is forgotten.
- **Agents.** A clientless agent never enters the world as a client does, so nothing would bring its servitor back. `AgentFactory` drops the
  stored row when it loads the agent (`DropStoredSummon`), as the reference's `dropStoredSummons` does. The reference needs this because its
  summon condition refuses any summon while a row exists; the port's condition reads only the servitor out in the world, so the row is dropped
  to keep the store to what is out, and no agent is refused a summon by a row it does not hold.
- **Deleting a character.** The row is deleted with the character (`MySqlCharacterStore.Delete`).

The real client's restore is not yet reachable in practice. The port does not load the skills of a character from the database (the
skill tables of a character come with the milestones that add them), so a character that enters the world knows no summon skill, and the
restore forgets its row. The path is tested through an agent that is given its skill, `BridgeSummonTests.A_saved_servitor_comes_back_with_its_vitals_and_time_when_its_character_is_loaded`.

## The bridge

- **Observation.** `SelfState` carries `servitor_object_id`, `servitor_hp`, `servitor_max_hp`, `servitor_mp` and `servitor_max_mp` when the
  agent has a servitor out. A dead servitor is still reported, with zero HP, until it decays. The fields are zero when none is out.
- **Skills learned by the agent.** The mage learns Summon Kat the Cat, which its tree gives as a trainer skill (`learnedByNpc`), so the
  agent learns it with the other class skills of its level. `ClassSkillLearning.LearnClassSkills` takes both kinds, as the reference's
  `learnClassSkills` does through `getAvailableSkills`. Before M10a it took the automatic ones only, which would have left the mage without
  its summon.
- **Class of an agent.** The mage is class 11, Human Wizard, a second profession. The client's creation keeps the base classes, but an agent is
  made of any class of the datapack, as the reference makes it. `CharacterCreation.Create` takes a `forAgent` flag that lifts the base-class
  check and the account's character limit for agents only.
- **Reagent top-up.** Before a skill is cast the agent's reagent is topped up to the count the skill spends (`ActionExecutor.TopUpReagent`),
  as the reference does, because agents train for hours and nobody supplies them. The top-up is for agents only.
- **Commanded attack.** An attack action and a cast that lands send the servitor after the same monster (`ActionExecutor.CommandServitorAttack`).

## Compared with the reference

- The reference's servitor keeps the summon's buffs in `character_summon_skills_save` when it leaves and restores them when it returns. The
  port stores neither the buffs nor the table, so a servitor comes back with no buffs. The effects of the servitor are not in the store yet.
- The servitor does not regenerate HP or MP. The port has no regeneration for any creature yet, so a servitor heals only with its owner's
  Servitor Heal and Recharge.
- The servitor has no experience of its own, and its level does not change. The reference's `SummonStat` and its level-up are not ported.
- Removing a dead servitor's row is done when its owner is next saved, not when the servitor dies as the reference does. The two differ only
  when the server stops in between.
- `canSummon` does not check the spawn and teleport protection of the character, or whether it is mounted, which the reference's condition
  checks.
- The Summon effect's `consumeItemInterval` default is four minutes for every servitor; the reference's siege-weapon interval of one minute
  is not ported, since no siege is.
- The reference's `Summon` effect is run through `player.setPet`; the port sets `Player.Summon`, and nothing sends the client the pet packets
  (`PetInfo`, `SetSummonRemainTime`, `ExPartyPetWindowAdd`). A real client does not see the servitor yet.
- The resurrection of a summon is not ported. A dead servitor decays and is summoned again, which the trainer does.

## What is not here

- The pets: `Pet` and `BabyPet`, the 49 pet templates with their stats per level, the control items, feeding and the pet inventory are M10b.
- The servitor's effects in the store (`character_summon_skills_save`), and the regeneration of every creature.
- The client packets for a summon.

## Verification

- `ServitorTests`: the vitals and the life time at the start, the time running out, the item taken at each interval and the servitor leaving
  when the owner has none, the corpse decaying and the owner's summon cleared, and the task taking a servitor out when the item is gone.
- `SummonEffectTests`: the servitor placed beside its owner and following it, one summon per character, a template or an effector that makes
  nothing, the commanded attack and the return to following, and the walk back when the owner is far.
- `SummonStoreTests` and `SkillReagentTests`, `ConsumeItemTests`: the row saved and removed with the character, the restore forgotten for an
  unknown skill, the refusal and the spending of a reagent, and the count taken across the stacks.
- `PartyRewardsTests.A_member_with_a_servitor_takes_the_servitor_s_multiplier_of_its_share`: the party's split with a servitor's multiplier.
- `BridgeSummonTests` (through gRPC, on the shipped datapack): the mage summons Kat the Cat with its reagent topped up, the servitor stays out
  across two resets and in its owner's instance, a stored row is dropped when the agent is created again and the mage summons again, the
  commanded attack reaches the servitor, Servitor Heal restores the servitor, and a saved servitor comes back with its HP and time.
- `MySqlCharacterStoreTests.A_stored_servitor_is_saved_replaced_read_back_and_removed_for_its_owner` ran against MariaDB on a throwaway schema.

The M10a exit criterion of the plan is met. The bridge part (a summon across two resets, the servitor fields in the observation) is run by
`BridgeSummonTests`. The trainer's part is run by hand: `python -m human.smoke_test` from the reference's `rl/python`, unchanged, against the
server started with `dotnet run --project src/L2.Host -- --role both`. The Python is 3.12, in a venv outside both repositories, with
`rl/python/requirements.txt` plus `gymnasium` and `numpy` (the two that `human/party_tactics.py` imports; `requirements-train.txt` adds torch, which
the smoke test does not use). Two runs on the same characters both finished with exit code 0, and the mage's servitor was summoned in each. Each run saw four monster deaths; the random policy did not kill all
fifteen monsters in its thousand ticks, and the test reports that as an exhausted tick budget, which the criterion does not require. The second
run loaded the same four characters again, but it does not test the block by a stored row: no `character_summons` row was left for them after the
runs. That block is tested by `BridgeSummonTests`.

The first run also logged a defect of M7, fixed with this milestone: a monster's thinking failed with `Collection was modified` when an attack
landed on it while it chose its target, because the hate list was read by the thinking and written by the attack on different threads. The list
is locked now, and `AggroListTests` reproduces the failure without the lock.
