# Glossary

The terms the port and the reference share, and the ones this repository adds. Each entry names where the term is defined or used.

| Term | Meaning |
|---|---|
| **Affect scope** | The set of objects an effect applies to: the caster, the target, the party, the clan, the area. The skill's scope is read from its target type and affect range. See [skills-effects-conditions.md](skills-effects-conditions.md). |
| **Agent** | A character the training bridge drives without a client. Agents belong to the `rl_agents` account and act through `PlayerAi`. See [grpc-training-bridge.md](grpc-training-bridge.md). |
| **Attack flow** | The reference's `doAttack`/`OnHitTimer` path: an attack is decided at its start and lands on a later game tick. `AttackFlow` and `HitTaskManager`. See [combat-and-formulas.md](combat-and-formulas.md#the-attack-flow). |
| **Bridge** | The gRPC service `L2.GameServer.Rl` that serves `proto/l2env.proto` to the Python trainer. It binds loopback only and has no authentication. |
| **Datapack** | The XML content under `data/`, trimmed from the reference's `dist/game/data/`. Its dialect is the reference's; only the loaders are rewritten. See [datapack-trim.md](datapack-trim.md) and [data-layer.md](data-layer.md). |
| **Dynamic instance** | A `InstanceWorld` created at run time by the bridge or an admin command, with its own id, its own objects and no visibility across the boundary. See [instances.md](instances.md). |
| **Effect** | A skill's handler, such as `Buff`, `Root` or `MagicalDamage`. The port names them as the datapack does and dispatches them through a hand-written table. See [skills-effects-conditions.md](skills-effects-conditions.md). |
| **Enchant level** | The `+n` of an item, raised by a scroll. The functions of `Stats.EnchantFunc` read it while the item is worn. See [items-enchant-henna.md](items-enchant-henna.md). |
| **Episode** | One training run between `Reset` calls of the bridge. `EpisodeManager` owns its bookkeeping. |
| **Game tick** | The 100 ms heartbeat of `GameTimeTaskManager`. Movement, effects, casts, AI and regeneration read it. See [game-time.md](game-time.md). |
| **GM audit** | The per-game-master log of administrative commands under `{LogDirectory}/GMAudit/`. See [hardening.md](hardening.md#gm-audit). |
| **Henna** | A High Five symbol: a dye drawn into one of a character's three slots, adding some attributes and taking others. See [items-enchant-henna.md](items-enchant-henna.md#hennas). |
| **Ignore rule** | An unknown client packet, or one sent in the wrong state, is logged once and never answered with a disconnect. See [appendix B](appendix-b-client-packets.md). |
| **Interaction/session key** | The four integers of a play request: `PlayOk1`, `PlayOk2`, `LoginOk1`, `LoginOk2`. See [login-server.md](login-server.md). |
| **Link** | The TCP connection on `127.0.0.1:9014` between the login and the game half. See [interserver-protocol.md](interserver-protocol.md). |
| **Milestone (M0…M13, O1, O2)** | A step of [PLAN.md](../PLAN.md) with its own exit criterion. |
| **Object id** | The identifier of a world object, allocated by `IdAllocator` from the `IdManager.ini` range. |
| **Paperdoll** | The slots a character wears items in, mapped from the item's body part. See [items-enchant-henna.md](items-enchant-henna.md). |
| **Ported file** | A C# file whose structure follows a specific reference Java file; its header names the file, and `NOTICE` records the licence. |
| **Region grid** | The 2048 × 2048 × 2000-unit world grid with 27-neighbour activation and an instance filter. See [world-model.md](world-model.md). |
| **Sandbox** | The small world the port serves: the Giran square point and the trainer's Timak point, on-demand spawns, no open world. See [ai-and-sandbox.md](ai-and-sandbox.md). |
| **Servitor** | A summoned creature of M10a (`Servitor`), as opposed to a pet (M10b). See [pets-and-summons.md](pets-and-summons.md). |
| **Shutdown phase** | One step of the ordered stop: bridge, clients (disconnect and save), then the rest. See [hardening.md](hardening.md#ordered-stop). |
| **Smoke test** | The trainer's `python -m human.smoke_test`, the decisive unchanged-client check of the bridge. See [pets-and-summons.md](pets-and-summons.md). |
| **Stat function** | A step of a statistic's calculator: `set`, `add`, `mul`, `div`, `share`, `enchant`, `enchanthp`, or one of the 18 formula functions. See [combat-and-formulas.md](combat-and-formulas.md). |
| **Target handler** | The class that resolves the targets of a skill by the skill's target type. 34 are ported. See [skills-effects-conditions.md](skills-effects-conditions.md). |
| **Template** | A datapack definition: an item (`ItemTemplate`), a skill level (`Skill`), an NPC (`NpcTemplate`), a player class (`PlayerTemplate`). |
| **Trim** | The process of copying only the content the sandbox needs from the reference datapack. See [datapack-trim.md](datapack-trim.md). |
| **Vital** | HP, MP or CP. A vital's maximum is a statistic; the current value is the creature's state. |
| **World objects** | Everything in the region grid: players, monsters, summons. The bridge's `Stats.world_objects` counts them. |
