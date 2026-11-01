# Bridge porting notes

The behaviours of the reference bridge that the trainer relies on. The list is `ref:rl/TRAINING.md` §2.8, which was checked there against
`L2EnvService.java`, `EventCollector.java`, `AgentFactory.java` and `ActionExecutor.java`. This page says what the port does for each. The
contract itself is in [grpc-training-bridge.md](grpc-training-bridge.md).

## Behaviours the trainer relies on

| # | Reference behaviour | Port |
|---|---|---|
| 1 | `Step` is global. It returns the observations of every registered agent and drains the events of all of them, so two environments on one server take each other's events. | The same. |
| 2 | `CreateAgent` for a registered agent returns it as it is, in its old instance and at its old home point. | The same (see "Asking twice" in [grpc-training-bridge.md](grpc-training-bridge.md)). |
| 3 | An empty id list in `RemoveAgent` and in `Reset` means every agent on the server. | The same. |
| 4 | `Reset` does not touch the monsters. An agent whose instance no longer exists goes back to the open world. | The same. An unknown instance id on creation also goes to the open world (`AgentFactory.ResolveInstance`), as the reference's `resolveInstance` falls back to instance 0. |
| 5 | Damage arrives late: the notice is raised on the tick that lands the hit, which can be one tick after the action. | The same. |
| 6 | Events are duplicated in PvP. | Not reproduced. The port has no PvP in scope (M7 and O1). |
| 7 | A move or an attack that a cast postpones counts as a success, and `actions_failed` does not show it. | The same. |
| 8 | With `keep_buffs`, `Reset` strips only the debuffs. Buffs and toggles run on until they expire or their carrier dies. Without it, every effect that does not last through a death is stripped. | The same. |
| 9 | A weapon above the character's expertise takes the grade penalty: the C-grade weapon of a DD or a healer at level 40 without Expertise C. | The same, through the datapack's passive skills 4270, 6209 and 6213 (M9a). |
| 10 | There is no geodata, so the height of a scene point is set by hand. | The same. Movement is a straight line; path-finding waits for geodata. |
| 11 | `tick_ms` is wall-clock time. The game cannot be paused or sped up. | The same. The game clock is the scheduler's tick. |
| 12 | Progress persists between runs: a character is loaded by its name with its place, vitals and items. | The same. |
| 13 | A refused cast counts as an action that failed. The reason is not sent to the trainer. | The same. A check the port cannot evaluate is refused the same way, and that refusal is counted. |
| 14 | A skill asked for while another cast is under way is refused and counted, but it is kept: it starts when the running cast lands. A later request replaces it. An aborted cast does not start it, and the same skill again, or one in its reuse delay, is not kept. | The same (`SkillCastFlow.Start` and `StartQueued`). The reference's queue is also cleared by a transformation, which the port does not have. |

## Where the port does not match yet

These are not in the list above, but they change what the trainer sees. Each one has a milestone or a reason in its page.

- **Regeneration.** The reference starts a regeneration task for each player and each attackable in an active region
  (`CreatureStatus.startHpMpRegeneration`, called from `WorldRegion`). The port has the formulas (`Formulas.Regen.cs`) and no task that applies them,
  so no creature gets HP or MP back over time. This is open for M11 and is the largest difference the trainer can see in a long episode.
- **Death penalty, experience loss and player drops.** The reference's `AgentFactory` calls `setOnEvent(true)` on each agent. That switches off the
  death experience penalty (the shipped `Delevel` is on), the drops on death and the death-penalty buffs, for that character only. The port has none
  of the three for anyone. An agent therefore loses no experience and drops nothing, as in the reference, but the per-character flag that would keep
  them off does not exist, and it cannot be added until the penalty is written for ordinary characters.
- **The servitor** is not regenerated and does not gain experience (M10a, [pets-and-summons.md](pets-and-summons.md)).
- **Skill damage** is not an event on either server (see [grpc-training-bridge.md](grpc-training-bridge.md#events)). This is parity, so it is kept.
