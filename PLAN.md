# Plan — C#/.NET 8 Lineage II High Five server (sandbox port of L2J Mobius CT 2.6)

## Context

The reference server is `c:\MyProjecs\l2J-Mobius-CT-2.6-HighFive\` — a refactored L2J Mobius CT 2.6 (High Five) fork: ~400k LOC of Java in `java/`, 306k LOC of runtime-compiled datapack scripts, 2,896 datapack XML files, 116 MySQL tables, and a custom gRPC "RL bridge" (`java/.../gameserver/rl` + `rl/`) that lets a Python PPO trainer drive four characters without a game client. That bridge is the live project: `rl/TRAINING.md` documents training series run against it, and `rl/python/` is a working trainer.

Two things make this port tractable rather than a rewrite from scratch:

1. **The reference repo already contains a reimplementation spec.** `docs/` holds 44 documents / 18,415 lines written specifically so "an experienced developer — or another model — can reimplement it in a different programming language": byte-level protocol and crypto, full opcode tables (`appendix-b/c`, 7,787 lines), combat formulas with constants (`appendix-d`), the complete database schema (`appendix-e`), the exact 17-section boot order (`09`), and an ordered porting checklist (`35-reimplementation-checklist.md`). The port follows that spec; the Java sources are the tie-breaker when the spec is silent.
2. **The datapack XML is the real asset** (20,892 items, 8,136 skills, 11,179 NPC templates, 180 hennas, 49 pets, 3,002 zones). Keeping its dialect byte-compatible means content ports unchanged and only the loaders are rewritten.

The goal is a **single .NET 8 program** that starts login + game together, serves a real Lineage II client and the existing Python trainer, and implements combat, equipment, enchanting, hennas, pets, shots and the training bridge inside **a small sandbox at Giran central square (82512, 148649, -3495)** — no open world, no quests, no service NPCs, no Kamael. English documentation is written in `docs/` alongside each milestone.

**Priority rule.** The decisive deliverable is the Python trainer running unchanged against the C# server. Everything the gRPC contract touches is mandatory and comes early; everything it does not touch (PvP/karma/duel, Olympiad, the long tail of admin commands) is optional and comes after the bridge passes parity. See *Work breakdown* and *Optional, after parity*.

## Scope decisions (confirmed)

- **One process, loopback link.** One host executable runs both servers as .NET hosted services. The inter-server link stays real TCP on `127.0.0.1:9014` with the original Blowfish framing, so the halves stay protocol-compatible and can be split across machines later.
- **Datapack: copy and trim** into this repo, original XML format preserved.
- **Kamael: removed** from playable data and code.
- **No service NPCs.** Guards are the only NPC type, implemented as a monster class. Class change, skill learning and server administration are reached through GM admin commands and player voiced chat commands.
- **Sandbox only, no global spawns.** `spawns/**` (187 files, 29,540 spawn points) is not ported and `SpawnData` is not implemented. Mobs appear only on demand — admin command or gRPC `SpawnNpc`.
- **Party and dynamic instances are in scope, because the bridge contract requires them.** `rl/proto/l2env.proto` exposes `FormParty`, `CreateInstance` and `DestroyInstance`, and `instance_id` is a field of `CreateAgentRequest` and `SpawnNpcRequest`; `rl/python/shared/l2env/client.py:74` and `:83` call them. Quest-style scripted instances are still out of scope — only the dynamic instance world (id allocation, per-instance object isolation, teleport in/out, destruction) and the Party object with its affect scopes.

## Target stack and layout

.NET 8, C# 12, `nullable enable`, central package management (`Directory.Packages.props`). MySqlConnector + Dapper, Grpc.AspNetCore + Grpc.Tools, xUnit + FluentAssertions, Serilog behind `Microsoft.Extensions.Logging`. No ORM, no reflection-scanned plugin loading.

**Analyzer posture.** `TreatWarningsAsErrors` is on from M0 with an explicit, documented suppression list in `Directory.Build.props`; `nullable enable` is turned on project by project (Commons and Network from M0, GameServer per namespace as it is ported) rather than repo-wide on day one. Porting null-heavy Java under repo-wide strict nullability produces annotation churn that hides real bugs; the suppression list is reviewed at each milestone and shrinks over time.

```
L2.sln
src/
  L2.Commons/           INI reader, scheduler, crypto, DB access, utils
  L2.Network/           async socket framework, buffers, packet pipeline
  L2.LoginServer/       auth, session keys, game-server registry
  L2.GameServer/        world, actors, movement, combat, skills, items, AI, admin
  L2.GameServer.Rl/     gRPC bridge (only project referencing Grpc.*)
  L2.Host/              single entry point, hosts both servers
  L2.Tools.DbInstaller/ schema installer
tests/
  L2.Commons.Tests/ L2.Network.Tests/ L2.GameServer.Tests/ L2.Integration.Tests/
config/                 merged .ini + .xml configuration (see below)
data/                   trimmed datapack
sql/                    schema, copied from dist/db_installer/sql (keeps its game/ and login/ subdirectories)
proto/l2env.proto       copied verbatim from the Java repo
docs/                   English documentation
```

**Design posture.** The Java server is ~1,900 static singletons with a hand-ordered 300-line constructor. Do not reproduce that, and do not go to the opposite extreme either: infrastructure (config, DB, scheduler, logging, network) goes through `Microsoft.Extensions.DependencyInjection`; data registries and world managers are **interfaces registered as singletons but initialized explicitly in a written-out ordered bootstrap**, because the order in `docs/09-game-server-bootstrap.md` *is* the dependency graph and hiding it inside lazy `getInstance()` equivalents is what makes the Java version fragile. Split the four god-objects at port time, not after: `Player` (15,413 LOC), `Creature` (7,611), `AttackableAI` (2,796), `Formulas` (2,180), plus `EffectList` (1,954).

**Documentation naming.** This repo's `docs/` uses **names without numbers** (`world-model.md`, `combat-and-formulas.md`, …). The reference repo's numbering is not mirrored, because its numbers mean different things (`09` is bootstrap there, `10` is the world model, `19` is items) and two differently numbered trees in play at once guarantees mis-citation. Appendices keep the reference repo's exact letters so they can be cited across both trees: `appendix-a-protocol-notation`, `appendix-b-client-packets`, `appendix-c-server-packets`, `appendix-d-combat-formulas`, `appendix-e-database-schema`.

## Licensing

The reference sources are MIT (`Copyright (c) 2013 L2jMobius`, header in every `java/**/*.java`), so a C# port is permitted. MIT requires the copyright notice to travel with substantial portions, and this is a line-by-line port: at M0 add a root `NOTICE` reproducing the L2jMobius MIT notice, state the derivation in `README.md` and `LICENSE`, and keep an attribution header in ported files whose structure follows a specific Java class.

## Configuration merge

Java ships `dist/login/config/` (5 `.ini`) and `dist/game/config/` (26 `.ini` + 46 under `Custom/` + 9 XML + 2 txt). All five login files collide by name with game files. Merge into one `config/` tree:

- `Interface.ini` — byte-identical in both; one copy.
- `Database.ini` — identical except pool size; one copy, keep the larger. Both already point at the same database (`l2jmobiush5`, pool 5 vs 100).
- `Network.ini`, `Threads.ini` — same keys, different values. One file with a `[Login]` / `[Game]` section override on top of shared defaults; the INI reader gains section support for exactly this.
- `Server.ini` — genuinely disjoint key sets. Split into `LoginServer.ini` and `GameServer.ini`, with the shared link port (`9014`) and `DatapackRoot` lifted into `Shared.ini`.
- Keep `General.ini`, `Player.ini`, `Rates.ini`, `NPC.ini`, `FloodProtector.ini`, `IdManager.ini`, `GeoEngine.ini`, `Development.ini`, `Feature.ini` and the `Custom/` subset that survives trimming. `PVP.ini` and `Olympiad.ini` come in only with their optional milestones. Drop the siege/territory/seven-signs/Gracia/coliseum/conquerable-hall configs.
- Add `Custom/Sandbox.ini`: start and respawn coordinates, sandbox radius, the on-demand mob roster, PvP mode.
- Keep `Custom/RlBridge.ini` verbatim — the Python side reads the same keys.
- `AccessLevels.xml`, `AdminCommands.xml`, `ClassMaster.xml`, `Scripts.xml` (as a handler allow-list rather than a compiler input), `default-ipconfig.xml`, `hexid.txt`, `chatfilter.txt` carry over.

## Datapack trim

Copy into `data/`, original format:

| Keep | Source | Size |
|---|---|---|
| items (weapons, armour, jewellery, shots, pet collars, enchant scrolls, tattoo items 485–496) | `stats/items/**` | 15 MB, 20,892 items |
| skills | `stats/skills/**` | 15 MB, 8,136 skills |
| NPC templates — monsters, raid bosses, guards, pets, servitors only | `stats/npcs/**` filtered | ~10 MB of 27 MB |
| players: classList, templates, skillTrees, experience, experienceLoss, karmaLoss, initialEquipment, initialShortcuts | `stats/players/**` | 4.5 MB |
| hennas (the real "tattoo" mechanic), statBonus, hitConditionBonus, enchantHPBonus, armorsets | `stats/*.xml`, `stats/armorsets/` | 1 MB |
| pets | `stats/pets/`, `PetSkillData.xml` | 3.4 MB |
| enchanting | `EnchantItem*.xml`, `EnchantSkillGroups.xml` | 100 KB |
| players support | `CategoryData.xml`, `SkillLearn.xml`, `LevelUpCrystalData.xml` | 240 KB |
| sandbox zones | subset of `zones/` | small |
| admin + petmanager + observation + common HTML | `html/{admin,observation,petmanager,common}` | ~1.5 MB |
| XSD schemas (authoritative field spec for the C# loaders) | `xsd/` | reference |

`instances/Olympiad/` and `html/olympiad` come in only with the optional Olympiad milestone.

Dropped: `spawns/**`, `scripts/quests/**`, `scripts/ai/**`, `village_master/`, `multisell/`, `buylists/`, `teleporters/`, `augmentation/`, `transformations/`, `cubics/`, `fishing/`, `Doors.xml`, `Routes.xml`, `Recipes.xml`, `lang/`, the non-Olympiad `instances/**`, and ~3,000 dialogue HTML files. `geodata/` ships empty in the reference repo (`dist/game/data/geodata/` holds only `Readme.txt`), so line of sight stays permissive — unchanged behaviour, and the sandbox is flat.

**Kamael removal.** Drop class ids 123–136 from the class enum and `classList.xml`, delete their skill trees and templates, remove the 13 Kamael `CategoryType` members and `kamael_town` map region, and drop `AllowKamael`. One nuance to accept deliberately: `races="KAMAEL"` appears as a *restriction* attribute across 88 datapack files (52 of them under `stats/items`). Keep `Race.Kamael` in the race enum as a non-playable value so those files parse unchanged, rather than scrubbing them. The race is unreachable from character creation, class change and skill trees, which is what "not ported" means in practice. A follow-up script can delete the Kamael-only items if you want them gone from the data too.

## Database

Reuse the existing MySQL database (`l2jmobiush5`) — same schema, no migrations. Copy `dist/db_installer/sql/` into `sql/` for fresh installs, keeping its `game/` and `login/` subdirectories.

**Note a doc/config discrepancy and follow the config.** `docs/35-reimplementation-checklist.md` states that login and game are separate schemas installed separately, but both shipped `Database.ini` files point at the same database `l2jmobiush5`. The deployed reality wins: one schema, one connection string. The installer still applies the two SQL subdirectories in order.

**Existing characters are supported only after a Kamael check.** The claim "existing characters keep working" does not survive removing class ids 123–136. At M0 the DB installer gains a preflight: report `SELECT COUNT(*) FROM characters WHERE classid BETWEEN 123 AND 136` (and the same for `base_class`), and refuse to start the game server until those rows are deleted or reassigned by an operator-run script shipped in `sql/`. No silent migration.

Port only the tables the scope touches: `accounts`, `account_data`, `accounts_ipauth`, `gameservers`, `characters` + the `character_*` satellites in scope (skills, skills_save, shortcuts, hennas, subclasses, variables, item_reuse_save, pet_skills_save, summons, summon_skills_save), `items`, `item_attributes`, `item_elementals`, `item_variables`, `pets`, `punishments`, `global_variables`, `announcements`. `olympiad_*`, `heroes`, `heroes_diary` come in with the optional Olympiad milestone. Leave the siege/clan-hall/seven-signs/fishing/auction tables in the schema, unused.

Access layer: `IDbConnectionFactory` over `MySqlDataSource` (ADO.NET pools by connection string — there is no Hikari to port), Dapper for mapping, SQL kept as `const string` next to its owner, mirroring the Java idiom so the two can be diffed.

## Work breakdown

Milestones are ordered by dependency. Each one ends with its documentation page(s) **and** a stated exit criterion — a test that is green or a behaviour visible in the client or the trainer. "Docs written" is not an exit criterion on its own.

**M0 — Foundation.** Solution, projects, analyzers, central packages. `IniConfigReader` with typed getters, defaults, `GetIntArray(delimiter)`, `GetEnum`, `GetDuration` and section overrides. Logging. `IScheduler` (`Schedule`, `ScheduleAtFixedRate`, `Execute`) over `System.Threading` with a high-priority queue, replacing `commons/threads/ThreadPool`. `IDbConnectionFactory`. `IdAllocator` (bitset + startup DB cleanup). Config merge performed. `.gitignore` replaced — it is currently the GitHub **C** template with no `bin/`, `obj/`, `.vs/` or `*.user` entries, so the first build would show build output as untracked; use the GitHub `VisualStudio` template. `NOTICE` and licensing statement added. DB installer preflight including the Kamael-character check.
*Exit:* `dotnet build` clean with the documented suppression list; INI reader tests (section overrides, `GetIntArray`) green; installer runs against a fresh schema and against the existing database.
*Docs:* `overview`, `solution-layout`, `configuration`, `database`.

**M1 — Crypto and network framework.** Blowfish-ECB with *variable* key length (16 / 22 / 40 bytes — the Java code is explicit that 16 must not be hard-coded), XOR-of-dwords checksum, the XOR-pass obfuscator (loop from byte 4 to size−8, key written at size−8), the login cipher with its pre-generated pool of twenty session keys, and the game cipher (rolling 16-byte XOR *with ciphertext feedback* on bytes 8–11 — `raw ^ key[i & 15]` alone will not interoperate; disabled in the shipped config but implemented). SHA-1 + Base64 passwords. RSA/ECB/NoPadding with the scrambled modulus. Network: `ConnectionListener` on `Socket.AcceptAsync`, per-connection read loop over `System.IO.Pipelines` with the 2-byte little-endian length prefix (max 65,533; `dataSize <= 0` is a keep-alive), `ArrayPool<byte>` buffers with `BinaryPrimitives` little-endian accessors, parse-on-IO / execute-on-worker split via a bounded `Channel`, and per-connection independent writer loops — deliberately *not* reproducing the Java global `PENDING_CLIENTS` fair-send queue, which is a contention point whose only observable effect is write ordering across clients.
*Exit:* Blowfish known-answer vectors at all three key lengths, checksum and XOR-pass round-trips, game-cipher round-trip including feedback, SHA-1+Base64 verified against a real row from the existing `accounts` table.
*Docs:* `networking`, `cryptography`.

**M2 — Login server and inter-server link.** Boot sequence, RSA key pool, `Connected → AuthedGg → AuthedLogin` state machine, the 6 client opcodes and 11 server opcodes, account auto-create, failed-login IP banning, four-int session keys, `servername.xml`, the `gameservers` table. Then the link: blocking-socket codec, `InitLS → BlowFishKey → GameServerAuth → AuthResponse` handshake, and the 12 runtime packets.
*Exit:* a real client reaches the server list and `PlayOk`; the loopback link completes its handshake and survives a game-server restart.
*Docs:* `login-server`, `interserver-protocol`.

**M3 — Game bootstrap, world model, instances, movement, enter world.** Four sub-steps, each independently testable:

- **M3a — Bootstrap and world.** The ordered bootstrap, trimmed to the sections in scope, network bound last. `WorldObject → Creature → Playable → Player/Summon` and `Creature → Npc → Attackable`; the 2048×2048 region grid **in three dimensions** (3×3×3 neighbourhood, not 3×3) with activation propagated from any playable object.
- **M3b — Dynamic instances.** `InstanceWorld` + `IInstanceManager`: id allocation, per-instance object isolation in the region grid (visibility and broadcast never cross instances), teleport in and out, destruction with eviction, and `instanceId` threaded through object construction, spawning and broadcasts from the start. Required by `CreateInstance`/`DestroyInstance` and by the `instance_id` field in `CreateAgentRequest`/`SpawnNpcRequest`; retrofitting instance awareness into the world model later is a rewrite, which is why it is here and not in a late milestone.
- **M3c — Movement.** `MoveToLocation`, `StopMove`, `ValidatePosition`, heading, per-tick position integration from move speed, arrival detection and the move-to-pawn/chase offset used by AI, plus `GeoEngine` in its permissive no-geodata mode. The RL action space is `MoveTo`/`MoveRelative`, so movement is a first-class subsystem with its own tests, not a side effect of packet handling.
- **M3d — Enter world.** `Player` load/save, character select and create, death/revive/respawn (death state, `Revive`, the map-region respawn resolver, resurrection request flow), and client packet dispatch: the three-level table (u8 opcode → `0xD0` + u16 → `0x51` + i32 sub-id) and `0xFE` outbound with extended opcode `0x00` written as a bare `0xFE`, gated by connection state. Start with the ~60 packets enter-world needs; the full tables come in later milestones. Protocol versions 267/268/271/273 are handled in one place — a `ProtocolVersion` check at `ProtocolVersion` packet time that records the client build on the connection and is consulted by the few packets that differ.
- **Sandbox start point:** 82512 / 148649 / −3495 applied at creation, at respawn and on `//restart`, for every character regardless of race.

*Exit:* a real client creates a character, enters the world at the sandbox point, walks around with the server's position matching the client's, dies and respawns at the same point; an object spawned into an instance is invisible from the main world and vice versa; packet parse/serialize round-trip tests for the enter-world set green.
*Docs:* `bootstrap`, `world-model`, `instances`, `movement`, `game-network-protocol`.

**M4 — Datapack loaders.** Two sub-steps:

- **M4a — The XML dialect.** `IXmlReader` equivalent on `XDocument` with typed attribute helpers and XSD validation, then the three files that gate all content: the shared func/condition parser (`DocumentBase`, 1,807 LOC — add/sub/mul/div/set/share/enchant/enchanthp funcs plus `and/or/not/player/target/using/game` condition trees over ~90 string cases), the skill parser (`DocumentSkill`, 1,918) and the item parser (`DocumentItem`).
- **M4b — Registries.** Items, skills, skill trees, NPC templates, player templates, class list, experience, hennas, armour sets, pets, enchant data, categories. The 88 condition classes and the 165 effect names are **registered by a compile-time table, not reflection** — one generated/hand-written registry mapping the XML name to a constructor, so a missing handler is a build error instead of a silent content failure.

*Exit:* the trimmed datapack loads with the expected counts asserted (items, skills, NPC templates, hennas, pets, armour sets), and every `<effect name>` and condition name present in the data resolves in the compile-time registry. This is the regression test that catches content drift; it runs in CI from here on.
*Docs:* `data-layer`.

**M5 — Stats and combat.** The 127-member `Stat` enum with its XML keys, `Calculator` (ordered function list per stat, cached as function sets rather than values), the generic funcs and the 18 hard-coded formula funcs, base-stat tables. Then `Formulas`: physical / magical / blow / backstab / mana damage, crit and magic crit, hit-miss, shield block (failed / succeed / perfect), attack break, attack and cast speed, HP/MP/CP regeneration, element and trait bonuses, effect success. (Karma gain and loss move to the optional PvP milestone.) `appendix-d-combat-formulas.md` plus the constants table in `docs/17-combat-and-formulas.md` of the reference repo are the spec — port the constants verbatim (base 76, crit additive 77, magic scale 91, hit bounds 200..980/1000, soulshot ×2, blessed spiritshot ×4, blow soulshot 1.458, position 1.2/1.1/1.0, magic crit 2.5 PvP / 3 PvE). Attack flow: `DoAttack` → attack-type switch → hit task → `OnHitTimer` → `ReduceCurrentHp` → status layer; casting via magic-use tasks; attack-stance and the other task managers in scope. Shot state (`SoulShots`, `SpiritShots`, `BlessedSpiritShots`) on `Creature`.
*Exit:* `Formulas` unit cases reproduce the numbers in the appendix's worked examples; in the client, a character trades hits with a spawned mob and the damage numbers match a Java run of the same scene (same level, same gear, same skill).
*Docs:* `combat-and-formulas`.

**M6 — Skills and effects.** Four sub-steps, because this is the largest single body of ported code:

- **M6a — Core.** `Skill` (77 fields), effect scopes, the 37 target types / 14 affect scopes / 9 affect objects, `EffectList` with stacking, abnormal types and slot limits, buff duration and finish tasks, channelized skills, skill enchant groups.
- **M6b — Party.** The `Party` object (membership, leader, join/leave/disband, loot and exp distribution rules in scope, party broadcast) and the party-scoped affect scopes `PARTY`/`PARTY_PLEDGE`. Required by `rpc FormParty` and by every party buff the four-role trainer profiles use; the affect-scope table of M6a cannot be completed without it.
- **M6c — Target handlers.** The 34 target handlers from `scripts/handlers/target/**`.
- **M6d — Effect handlers.** The 165 effect handlers from `scripts/handlers/effect/**`, ported in waves ordered by how many skills reference them, so the common ones are usable early.

Skill learning without trainers: enable auto-learn on level-up plus a `.learnskills` voiced command.
*Exit:* per wave, the M4b resolution test stays green and the skills of the four trainer roles cast end-to-end in the client with correct effect duration and stacking; `FormParty` equivalents verified by a party buff landing on all members.
*Docs:* `skills-effects-conditions`, `party`.

**M7 — Mobs, guards and sandbox spawning.** `Npc → Attackable → Monster` (+ `RaidBoss`, `GrandBoss`) and **`Guard` as an `Attackable` subclass** — the Java `Guard` already extends `Attackable`, so "guards as a mob class" is the existing shape, minus `QuestGuard`. Everything under `Folk` (merchants, village masters, teleporters, doormen, trainers, warehouses, auctioneers, 7-signs priests) is not ported; nor are `Defender`/`FortCommander`/siege guards. AI: `AbstractAI → CreatureAI → AttackableAI` (think-active / think-attack / think-cast, aggro list, hate, clan help, flee), `PlayerAI`, `SummonAI`, the `Intention`/`Action` state enums, the six AI types and the skill-scope bucketing, pumped by an attackable-think task manager; chase uses the M3c movement layer. Aggro and drops on `Attackable`. **Spawning is on demand only:** a `SandboxSpawner` service with `//spawn`-style admin commands and the gRPC `SpawnNpc` path, backed by a roster in `Custom/Sandbox.ini`. No `SpawnData`, no spawn groups, no day/night or raid-boss spawn managers. Zones: load the small sandbox set; port `PeaceZone`, `ArenaZone`, `NoPvPZone`, `TownZone`, `DamageZone`, `EffectZone`, `ConditionZone`, `NoRestartZone`, `BossZone` and the cuboid/polygon/cylinder forms. (`FlagPvPZone` and `OlympiadStadiumZone` arrive with their optional milestones.)
*Exit:* an admin spawns a mob, it aggroes, chases, attacks, uses skills, loses interest and dies with drops; a mob spawned inside an instance stays there.
*Docs:* `ai-and-sandbox`, `zones`.

**M8 — Bridge vertical slice.** `L2.GameServer.Rl` comes alive here, not at the end. Copy `proto/l2env.proto` **verbatim**, generate C# with `Grpc.Tools`, and implement the subset the smoke test needs: `Ping`, `Stats`, `CreateAgent`, `RemoveAgent`, `SpawnNpc`, `DespawnNpc`, `CreateInstance`, `DestroyInstance`, `FormParty`, `Reset` and `Step` over the already-ported `MoveTo`/`MoveRelative`/`Attack`/`Stop` actions, with `ObservationBuilder` and `EventCollector` for damage and death events. `UseSkill` and `EquipItem` return "unsupported action" until M9/M10 land, and the failure is counted in `actions_failed` rather than throwing. The clientless-teleport fix (call the teleport-completion hook when there is no client, or every agent sticks outside the world after the first `Reset`) is in from the first commit. Bind loopback only; bridge failures never block startup.
*Exit:* `python -m human.smoke_test` kills a monster in a tick count comparable to the Java run; `Stats.tracked_npcs` and `agents` stay consistent across episodes and `world_objects` does not grow; agents still move and attack after the first `Reset`. From here on the smoke test runs as a CI regression on every milestone.
*Docs:* `grpc-training-bridge` (first half).

**M9 — Items and equipment.** Templates (`ItemTemplate → Weapon/Armor/EtcItem`), the 17 weapon types / 6 armour types / 39 etc-item types, the 32 body parts mapped to 25 paperdoll slots, `ItemContainer → Inventory → PlayerInventory` plus warehouse, freight and refund, weight and grade penalties, armour set bonuses, elemental attributes and the option pool. Enchanting: scrolls, support items, groups, rates, outcomes and the enchant HP bonus. Hennas (the High Five "tattoo"/symbol system, 180 entries) with the henna stat func and `character_hennas`. Tattoo items 485–496 and 2410 need no special code — they are plain `type="Armor"` chest pieces and arrive with the item data. Port the item handlers in scope: the six shot handlers, `EnchantScrolls`, `EnchantAttribute`, `ItemSkills`, `ItemSkillsTemplate`, `SummonItems`, `PetFood`, `ExtractableItems`, `Elixir`, `Book`, `RollingDice`, `Calculator`. Then wire the bridge's `EquipItem` action and the `ItemGrant` fields of `CreateAgentRequest` (`equip`, `auto_shot`, `consumable`) and the `items` block of `SelfState`.
*Exit:* in the client, equip and enchant an item, apply a henna, use soulshots; from the bridge, an agent created with an `ItemGrant` list comes up equipped with auto-shots on, and `EquipItem` succeeds.
*Docs:* `items-enchant-henna`.

**M10 — Pets and summons.** `Summon → Pet → BabyPet` and `Servitor`, the 49 pet templates with their per-level stat blocks, control items and `PET_COLLAR`, feeding and hunger, pet inventory and the pet-only equipment slots, pet skills, summon points, mount/dismount, and persistence in `pets` / `character_pet_skills_save` / `character_summons` / `character_summon_skills_save`. Carry over the two bridge-relevant traps the Java notes record: a stored servitor row blocks every later summon for a clientless character, and a summon's reagent must be topped up or the cast dies inside the condition with nothing reported. Then fill the `servitor_*` fields of `SelfState`.
*Exit:* summon a pet and a servitor in the client, feed, mount and dismount; a bridge agent summons a servitor across two consecutive `Reset` calls without the stored-row block, and the servitor fields appear in the observation.
*Docs:* `pets-and-summons`.

**M11 — Full bridge contract and trainer parity.** Finish the ten hand-written bridge classes (`RlBridge`, `RlConfig`, `L2EnvService`, `AgentRegistry`, `AgentFactory`, `AgentState`, `EpisodeManager`, `EventCollector`, `ObservationBuilder`, `ActionExecutor` — 2,125 LOC total; the other 81 Java files are generated protobuf) and preserve the documented semantics exactly, including the parts the Python side depends on: `Step` is global and drains events for *all* registered agents; an empty id list in `RemoveAgent`/`Reset` means every agent; `Reset` with `keep_buffs` strips only debuffs; `Reset` does not touch NPCs; damage events may arrive a tick late and are duplicated in PvP; agents are ordinary players flagged on-event so death penalty, exp loss and drops are off per character. Keep this the only project referencing `Grpc.*`.
*Exit:* the trainer-parity test below passes in full, and observations are diffed field by field against a Java run of the same scene.
*Docs:* `grpc-training-bridge` (complete), plus a porting-notes page listing the behaviours `rl/TRAINING.md` §2.8 relies on.

**M12 — Administration through the client.** Two sub-steps:

- **M12a — Registries and the sandbox set.** The 11 handler registries (admin, voiced, user, bypass, chat, item, action click / shift-click, target, punishment, community board), the 10 access levels from `AccessLevels.xml` with their per-level permissions, and command→level binding from `AdminCommands.xml`. Note the reference mismatch to fix rather than copy: 892 registered `admin_*` strings against 469 XML entries, so undeclared commands fall through the lookup — the C# port fails the build (or logs loudly) on an unbound command. Then the ~15 commands the sandbox cannot be driven without: `AdminAdmin`, `AdminHelp`, `AdminHtml`, `AdminSpawn`, `AdminTeleport`, `AdminGoto`, `AdminRecall`, `AdminKill`, `AdminHeal`, `AdminRes`, `AdminInvul`, `AdminLevel`, `AdminCreateItem`, `AdminEnchant`, `AdminTarget`, `AdminGm`, `AdminShutdown`, `AdminReload`.
- **M12b — The rest.** `AdminMenu`, `AdminEditChar`, `AdminEffects`, `AdminSkill`, `AdminAugment`, `AdminDestroyItems`, `AdminShop`, `AdminExpSp`, `AdminSummon`, `AdminDelete`, `AdminGmChat`, `AdminGmSpeed`, `AdminHide`, `AdminKick`, `AdminDisconnect`, `AdminOnline`, `AdminServerInfo`, `AdminAnnouncements`, `AdminMessages`, `AdminPunishment`, `AdminChangeAccessLevel`, `AdminZone`, `AdminDebug`, `AdminFightCalculator`, `AdminBuffs`, `AdminTransform`, `AdminRide`, `AdminInstance`. Drop the siege, territory, manor, Gracia, Hellbound, 7-signs, quest and pathnode ones.

Class change and noblesse via voiced commands backed by `ClassMaster.xml`. Keep `html/admin` (234 files) — the admin UI is HTML-driven.
*Exit:* M12a — a GM account drives a full sandbox session (spawn, kill, heal, item, enchant, teleport, reload) from the client; M12b — the admin menu's pages open without an unbound-command error.
*Docs:* `administration`.

**M13 — Hardening and release.** Flood protectors, secondary auth, shutdown coordinator with ordered persistence (bridge stopped before players are disconnected, while the scheduler and DB are still up), packet-debug logging, GM audit, startup report. Fill in the remaining opcode coverage for the packets the client exercises. Appendices: `appendix-a-protocol-notation`, `appendix-b-client-packets`, `appendix-c-server-packets`, `appendix-d-combat-formulas`, `appendix-e-database-schema`, `glossary`. Then `README.md` at the repo root: what this is, requirements, database setup, `dotnet run --project src/L2.Host`, the merged config layout, the sandbox, how to point `rl/python` at it, the licensing/attribution note, and what was deliberately left out.
*Exit:* a clean shutdown under load loses no character state; a long trainer run and a long client session both end without leaks in `Stats`.
*Docs:* `hardening`, appendices, `README.md`.

## Optional, after parity

Neither of these is needed by the trainer or by the sandbox goal; both are large. They start only once M11 is green.

**O1 — PvP, PK and duel.** PvP flag with its timer task, karma set/decay/threshold and the chaotic transition, kill handling, karma loss data, duel manager and its packets, `FlagPvPZone`, anti-feed and dual-box checks, and the PvP custom configs (announce, reward item, title colour). Brings in `PVP.ini`.
*Docs:* `pvp-and-pk`.

**O2 — Olympiad.** The period/cycle scheduler, registration queues, game-task slots and state machine, the normal / classed / non-classed / teams game modes, `OlympiadStadiumZone` and the four arena instance templates (on the M3b instance world), spectating, the hero system and its diary, and `olympiad_*` / `heroes*` persistence. Registration and status go through voiced commands and `//olympiad` admin commands instead of the arena NPC. Brings in `Olympiad.ini`, `instances/Olympiad/`, `html/olympiad`.
*Docs:* `olympiad`.

## Critical reference files

| What | Where |
|---|---|
| Porting order, pitfalls, milestones | `docs/35-reimplementation-checklist.md` |
| Boot order and why | `docs/09-game-server-bootstrap.md` |
| Crypto and wire format | `docs/03-cryptography.md`, `docs/02-networking-engine.md` |
| World model, movement, instances | `docs/10-game-world-model.md`, `docs/21-instanced-dungeons.md`, `java/.../gameserver/entity/actor/Creature.java`, `java/.../gameserver/entity/instancezone/InstanceWorld.java` |
| Party and groups | `docs/28-groups-and-social.md`, `java/.../gameserver/entity/groups/Party.java` |
| Opcode tables | `docs/appendix-b-client-packets.md`, `appendix-c-server-packets.md`, and `java/.../network/{ClientPackets,ExClientPackets,ServerPackets}.java` |
| Combat formulas | `docs/appendix-d-combat-formulas.md`, `docs/17-combat-and-formulas.md`, `java/.../mechanics/stats/Formulas.java` |
| XML dialect (the hard part) | `java/.../util/{DocumentBase,DocumentSkill,DocumentItem}.java`, `dist/game/data/xsd/` |
| Schema | `docs/appendix-e-database-schema.md`, `dist/db_installer/sql/{login,game}/` |
| Bridge contract and its traps | `rl/proto/l2env.proto`, `rl/TRAINING.md` §2.8, `java/.../gameserver/rl/*.java`, `rl/python/shared/l2env/client.py` |
| Role → class map for the docs | `CLAUDE.md` in the reference repo |

## Verification

- **Unit tests.** Blowfish against known vectors at all three key lengths; the XOR checksum and XOR-pass round-trips; the game cipher round-trip including feedback; SHA-1+Base64 against a row from the existing `accounts` table; packet parse/serialize round-trips for the enter-world set; `Formulas` cases against the constants table in `appendix-d`; INI reader including section overrides and `GetIntArray`; movement arrival and position integration.
- **Loader tests.** Load the trimmed datapack and assert the counts (items, skills, NPC templates, hennas, pets, armour sets); assert every `<effect name>` and condition name in the data resolves in the compile-time registry — this is the regression test that catches content drift.
- **Contract coverage test.** One test walks the 11 RPCs of `proto/l2env.proto` and asserts each is implemented (or explicitly declared unsupported with a reason) — the guard against the contract drifting away from `rl/python/`.
- **Integration.** `dotnet run --project src/L2.Host` starts both listeners and the loopback link in one command; a test harness walks login → server list → `PlayOk` → game connect → character select → enter world against a test schema.
- **Real client.** Connect a High Five client (protocol 267/268/271/273): create a character, confirm it spawns at 82512/148649/−3495, spawn a mob with an admin command, fight it, take and deal damage, equip and enchant an item, apply a henna, use soulshots, summon a pet, and exercise the admin menu.
- **Trainer parity — the decisive test.** Point the existing Python stack at the C# server unchanged: `python -m human.smoke_test` (expect a monster killed in a comparable tick count), then `python -m human.arena_loop`, then a short `python -m human.train_ppo` run. Check what `rl/TRAINING.md` says to check: `Stats.tracked_npcs` stays equal to the spawned count and `agents` to the party size across episodes (no leaks), `world_objects` does not grow, agents still move and attack *after* the first `Reset` (the clientless-teleport trap), and `algo.stop()` leaves zero agents. Diff observations field by field against a Java run for the same scene. The smoke test is a CI regression from M8 onward.
- **Side-by-side — on separate databases.** The Java server is used as the oracle for any behavioural question (a damage number, a buff duration, a packet byte) by running both and comparing. Give each server **its own schema**: dump `l2jmobiush5` and restore it as `l2jmobiush5_java`, point the Java config at that copy. Never run both against the same database — each server runs its own `IdManager`/`IdAllocator` with a startup cleanup pass over the same `characters` and `items` tables, so a shared database means colliding object ids and overwritten rows.
