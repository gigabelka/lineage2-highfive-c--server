# Plan — C#/.NET 8 Lineage II High Five server (sandbox port of L2J Mobius CT 2.6)

## Context

The reference server is `c:\MyProjecs\l2J-Mobius-CT-2.6-HighFive\` — a refactored L2J Mobius CT 2.6 (High Five) fork: ~400k LOC of Java in `java/`, 306k LOC of runtime-compiled datapack scripts, 2,896 datapack XML files, 116 MySQL tables, and a custom gRPC "RL bridge" (`java/.../gameserver/rl` + `rl/`) that lets a Python PPO trainer drive four characters without a game client. That bridge is the live project: `rl/TRAINING.md` documents training series run against it, and `rl/python/` is a working trainer.

Two things make this port tractable rather than a rewrite from scratch:

1. **The reference repo already contains a reimplementation spec.** `docs/` holds 44 documents / 18,415 lines written specifically so "an experienced developer — or another model — can reimplement it in a different programming language": byte-level protocol and crypto, full opcode tables (`appendix-b/c`, 7,787 lines), combat formulas with constants (`appendix-d`), the complete database schema (`appendix-e`), the exact 17-section boot order (`09`), and an ordered porting checklist (`35-reimplementation-checklist.md`). The port follows that spec; the Java sources are the tie-breaker when the spec is silent.
2. **The datapack XML is the real asset** (20,892 items, 8,136 skills, 11,179 NPC templates, 180 hennas, 49 pets, 3,002 zones). Keeping its dialect byte-compatible means content ports unchanged and only the loaders are rewritten.

The goal is a **single .NET 8 program** that starts login + game together, serves a real Lineage II client and the existing Python trainer, and implements combat, equipment, enchanting, hennas, pets, shots, PvP and Olympiad inside **a small sandbox at Giran central square (82512, 148649, -3495)** — no open world, no quests, no service NPCs, no Kamael. English documentation is written in `docs/` alongside each milestone.

## Scope decisions (confirmed)

- **One process, loopback link.** One host executable runs both servers as .NET hosted services. The inter-server link stays real TCP on `127.0.0.1:9014` with the original Blowfish framing, so the halves stay protocol-compatible and can be split across machines later.
- **Datapack: copy and trim** into this repo, original XML format preserved.
- **Kamael: removed** from playable data and code.
- **No service NPCs.** Guards are the only NPC type, implemented as a monster class. Olympiad, class change, skill learning and server administration are reached through GM admin commands and player voiced chat commands.
- **Sandbox only, no global spawns.** `spawns/**` (187 files, 29,540 spawn points) is not ported and `SpawnData` is not implemented. Mobs appear only on demand — admin command or gRPC `SpawnNpc`.

## Target stack and layout

.NET 8, C# 12, `nullable enable`, `TreatWarningsAsErrors`, central package management (`Directory.Packages.props`). MySqlConnector + Dapper, Grpc.AspNetCore + Grpc.Tools, xUnit + FluentAssertions, Serilog behind `Microsoft.Extensions.Logging`. No ORM, no reflection-scanned plugin loading.

```
L2.sln
src/
  L2.Commons/           INI reader, scheduler, crypto, DB access, utils
  L2.Network/           async socket framework, buffers, packet pipeline
  L2.LoginServer/       auth, session keys, game-server registry
  L2.GameServer/        world, actors, combat, skills, items, AI, olympiad, admin
  L2.GameServer.Rl/     gRPC bridge (only project referencing Grpc.*)
  L2.Host/              single entry point, hosts both servers
  L2.Tools.DbInstaller/ schema installer
tests/
  L2.Commons.Tests/ L2.Network.Tests/ L2.GameServer.Tests/ L2.Integration.Tests/
config/                 merged .ini + .xml configuration (see below)
data/                   trimmed datapack
sql/                    schema, copied from dist/db_installer/sql
proto/l2env.proto       copied verbatim from the Java repo
docs/                   English documentation
```

**Design posture.** The Java server is ~1,900 static singletons with a hand-ordered 300-line constructor. Do not reproduce that, and do not go to the opposite extreme either: infrastructure (config, DB, scheduler, logging, network) goes through `Microsoft.Extensions.DependencyInjection`; data registries and world managers are **interfaces registered as singletons but initialized explicitly in a written-out ordered bootstrap**, because the order in `docs/09-game-server-bootstrap.md` *is* the dependency graph and hiding it inside lazy `getInstance()` equivalents is what makes the Java version fragile. Split the four god-objects at port time, not after: `Player` (15,413 LOC), `Creature` (7,611), `AttackableAI` (2,796), `Formulas` (2,180), plus `EffectList` (1,954).

## Configuration merge

Java ships `dist/login/config/` (5 `.ini`) and `dist/game/config/` (26 `.ini` + 46 under `Custom/` + 9 XML + 2 txt). All five login files collide by name with game files. Merge into one `config/` tree:

- `Interface.ini` — byte-identical in both; one copy.
- `Database.ini` — identical except pool size; one copy, keep the larger. Both already point at the same database.
- `Network.ini`, `Threads.ini` — same keys, different values. One file with a `[Login]` / `[Game]` section override on top of shared defaults; the INI reader gains section support for exactly this.
- `Server.ini` — genuinely disjoint key sets. Split into `LoginServer.ini` and `GameServer.ini`, with the shared link port (`9014`) and `DatapackRoot` lifted into `Shared.ini`.
- Keep `General.ini`, `Player.ini`, `Rates.ini`, `PVP.ini`, `Olympiad.ini`, `NPC.ini`, `FloodProtector.ini`, `IdManager.ini`, `GeoEngine.ini`, `Development.ini`, `Feature.ini` and the `Custom/` subset that survives trimming. Drop the siege/territory/seven-signs/Gracia/coliseum/conquerable-hall configs.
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
| sandbox zones + olympiad arenas | subset of `zones/`, `instances/Olympiad/` | small |
| admin + olympiad + petmanager + common HTML | `html/{admin,olympiad,observation,petmanager,common}` | ~1.5 MB |
| XSD schemas (authoritative field spec for the C# loaders) | `xsd/` | reference |

Dropped: `spawns/**`, `scripts/quests/**`, `scripts/ai/**`, `village_master/`, `multisell/`, `buylists/`, `teleporters/`, `augmentation/`, `transformations/`, `cubics/`, `fishing/`, `Doors.xml`, `Routes.xml`, `Recipes.xml`, `lang/`, and ~3,000 dialogue HTML files. `geodata/` ships empty in the reference repo anyway, so line of sight stays permissive — unchanged behaviour, and the sandbox is flat.

**Kamael removal.** Drop class ids 123–136 from the class enum and `classList.xml`, delete their skill trees and templates, remove the 13 Kamael `CategoryType` members and `kamael_town` map region, and drop `AllowKamael`. One nuance to accept deliberately: `races="KAMAEL"` appears 683 times in item XML as a *restriction* attribute. Keep `Race.Kamael` in the race enum as a non-playable value so those 20,892 items parse unchanged, rather than scrubbing 65 files. The race is unreachable from character creation, class change and skill trees, which is what "not ported" means in practice. A follow-up script can delete the Kamael-only items if you want them gone from the data too.

## Database

Reuse the existing MySQL database (`l2jmobiush5`) unchanged — same schema, no migrations, existing characters keep working. Copy `dist/db_installer/sql/` into `sql/` for fresh installs; the 4 login tables and the game tables live in one schema already, so the merged config needs one connection string. Port only the tables the scope touches: `accounts`, `account_data`, `accounts_ipauth`, `gameservers`, `characters` + the `character_*` satellites in scope (skills, skills_save, shortcuts, hennas, subclasses, variables, item_reuse_save, pet_skills_save, summons, summon_skills_save), `items`, `item_attributes`, `item_elementals`, `item_variables`, `pets`, `olympiad_*`, `heroes`, `heroes_diary`, `punishments`, `global_variables`, `announcements`. Leave the siege/clan-hall/seven-signs/fishing/auction tables in the schema, unused.

Access layer: `IDbConnectionFactory` over `MySqlDataSource` (ADO.NET pools by connection string — there is no Hikari to port), Dapper for mapping, SQL kept as `const string` next to its owner, mirroring the Java idiom so the two can be diffed.

## Work breakdown

Milestones are ordered by dependency; each ends with the documentation page(s) for what it added.

**M0 — Foundation.** Solution, projects, analyzers, central packages. `IniConfigReader` with typed getters, defaults, `GetIntArray(delimiter)`, `GetEnum`, `GetDuration` and section overrides. Logging. `IScheduler` (`Schedule`, `ScheduleAtFixedRate`, `Execute`) over `System.Threading` with a high-priority queue, replacing `commons/threads/ThreadPool`. `IDbConnectionFactory`. `IdAllocator` (bitset + startup DB cleanup). Config merge performed. Docs: `00-overview`, `01-solution-layout`, `05-configuration`, `19-database`.

**M1 — Crypto and network framework.** Blowfish-ECB with *variable* key length (16 / 22 / 40 bytes — the Java code is explicit that 16 must not be hard-coded), XOR-of-dwords checksum, the XOR-pass obfuscator (loop from byte 4 to size−8, key written at size−8), the login cipher with its pre-generated pool of twenty session keys, and the game cipher (rolling 16-byte XOR *with ciphertext feedback* on bytes 8–11 — `raw ^ key[i & 15]` alone will not interoperate; disabled in the shipped config but implemented). SHA-1 + Base64 passwords. RSA/ECB/NoPadding with the scrambled modulus. Network: `ConnectionListener` on `Socket.AcceptAsync`, per-connection read loop over `System.IO.Pipelines` with the 2-byte little-endian length prefix (max 65,533; `dataSize <= 0` is a keep-alive), `ArrayPool<byte>` buffers with `BinaryPrimitives` little-endian accessors, parse-on-IO / execute-on-worker split via a bounded `Channel`, and per-connection independent writer loops — deliberately *not* reproducing the Java global `PENDING_CLIENTS` fair-send queue, which is a contention point whose only observable effect is write ordering across clients. Docs: `03-networking`, `04-cryptography`.

**M2 — Login server and inter-server link.** Boot sequence, RSA key pool, `Connected → AuthedGg → AuthedLogin` state machine, the 6 client opcodes and 11 server opcodes, account auto-create, failed-login IP banning, four-int session keys, `servername.xml`, the `gameservers` table. Then the link: blocking-socket codec, `InitLS → BlowFishKey → GameServerAuth → AuthResponse` handshake, and the 12 runtime packets. Docs: `07-login-server`, `08-interserver-protocol`.

**M3 — Game server bootstrap and enter world.** The ordered bootstrap, trimmed to the sections in scope, network bound last. World model: `WorldObject → Creature → Playable → Player/Summon` and `Creature → Npc → Attackable`, the 2048×2048 region grid **in three dimensions** (3×3×3 neighbourhood, not 3×3) with activation propagated from any playable object, `Player` load/save, character select and create. Client packet dispatch: the three-level table (u8 opcode → `0xD0` + u16 → `0x51` + i32 sub-id) and `0xFE` outbound with extended opcode `0x00` written as a bare `0xFE`, gated by connection state. Start with the ~60 packets enter-world needs; the full tables come in later milestones. **Sandbox start point:** 82512 / 148649 / −3495 applied at creation, at respawn (the map-region respawn resolver), and on `//restart`, for every character regardless of race. Docs: `02-bootstrap`, `09-world-model`, `13-game-network-protocol`.

**M4 — Datapack loaders.** `IXmlReader` equivalent on `XDocument` with typed attribute helpers and XSD validation, then the three files that gate all content: the shared func/condition parser (`DocumentBase`, 1,807 LOC — add/sub/mul/div/set/share/enchant/enchanthp funcs plus `and/or/not/player/target/using/game` condition trees over ~90 string cases), the skill parser (`DocumentSkill`, 1,918) and the item parser (`DocumentItem`). Then the registries: items, skills, skill trees, NPC templates, player templates, class list, experience, hennas, armour sets, pets, enchant data, categories. The 88 condition classes and the 165 effect names are **registered by a compile-time table, not reflection** — one generated/hand-written registry mapping the XML name to a constructor, so a missing handler is a build error instead of a silent content failure. Docs: `06-data-layer`.

**M5 — Stats and combat.** The 127-member `Stat` enum with its XML keys, `Calculator` (ordered function list per stat, cached as function sets rather than values), the generic funcs and the 18 hard-coded formula funcs, base-stat tables. Then `Formulas`: physical / magical / blow / backstab / mana damage, crit and magic crit, hit-miss, shield block (failed / succeed / perfect), attack break, attack and cast speed, HP/MP/CP regeneration, element and trait bonuses, effect success, karma gain and loss. `appendix-d-combat-formulas.md` plus the constants table in `17-combat-and-formulas.md` are the spec — port the constants verbatim (base 76, crit additive 77, magic scale 91, hit bounds 200..980/1000, soulshot ×2, blessed spiritshot ×4, blow soulshot 1.458, position 1.2/1.1/1.0, magic crit 2.5 PvP / 3 PvE). Attack flow: `DoAttack` → attack-type switch → hit task → `OnHitTimer` → `ReduceCurrentHp` → status layer; casting via magic-use tasks; attack-stance and the other task managers in scope. Shot state (`SoulShots`, `SpiritShots`, `BlessedSpiritShots`) on `Creature`. Docs: `10-combat-and-formulas`.

**M6 — Skills and effects.** `Skill` (77 fields), effect scopes, the 37 target types / 14 affect scopes / 9 affect objects, `EffectList` with stacking, abnormal types and slot limits, buff duration and finish tasks, channelized skills, skill enchant groups. Port the 165 effect handlers and 34 target handlers from `scripts/handlers/skill/**` into the assembly. Skill learning without trainers: enable auto-learn on level-up plus a `.learnskills` voiced command. Docs: `11-skills-effects-conditions`.

**M7 — Mobs, guards and sandbox spawning.** `Npc → Attackable → Monster` (+ `RaidBoss`, `GrandBoss`) and **`Guard` as an `Attackable` subclass** — the Java `Guard` already extends `Attackable`, so "guards as a mob class" is the existing shape, minus `QuestGuard`. Everything under `Folk` (merchants, village masters, teleporters, doormen, trainers, warehouses, auctioneers, 7-signs priests) is not ported; nor are `Defender`/`FortCommander`/siege guards. AI: `AbstractAI → CreatureAI → AttackableAI` (think-active / think-attack / think-cast, aggro list, hate, clan help, flee), `PlayerAI`, `SummonAI`, the `Intention`/`Action` state enums, the six AI types and the skill-scope bucketing, pumped by an attackable-think task manager. Aggro and drops on `Attackable`. **Spawning is on demand only:** a `SandboxSpawner` service with `//spawn`-style admin commands and the gRPC `SpawnNpc` path, backed by a roster in `Custom/Sandbox.ini`. No `SpawnData`, no spawn groups, no day/night or raid-boss spawn managers. Zones: load the small sandbox set plus `OlympiadStadiumZone`; port `PeaceZone`, `ArenaZone`, `FlagPvPZone`, `NoPvPZone`, `TownZone`, `DamageZone`, `EffectZone`, `ConditionZone`, `NoRestartZone`, `BossZone` and the cuboid/polygon/cylinder forms. Docs: `14-ai-and-sandbox`, `20-zones`.

**M8 — Items and equipment.** Templates (`ItemTemplate → Weapon/Armor/EtcItem`), the 17 weapon types / 6 armour types / 39 etc-item types, the 32 body parts mapped to 25 paperdoll slots, `ItemContainer → Inventory → PlayerInventory` plus warehouse, freight and refund, weight and grade penalties, armour set bonuses, elemental attributes and the option pool. Enchanting: scrolls, support items, groups, rates, outcomes and the enchant HP bonus. Hennas (the High Five "tattoo"/symbol system, 180 entries) with the henna stat func and `character_hennas`. Tattoo items 485–496 and 2410 need no special code — they are plain `type="Armor"` chest pieces and arrive with the item data. Port the item handlers in scope: the six shot handlers, `EnchantScrolls`, `EnchantAttribute`, `ItemSkills`, `ItemSkillsTemplate`, `SummonItems`, `PetFood`, `ExtractableItems`, `Elixir`, `Book`, `RollingDice`, `Calculator`. Docs: `12-items-enchant-henna`.

**M9 — Pets and summons.** `Summon → Pet → BabyPet` and `Servitor`, the 49 pet templates with their per-level stat blocks, control items and `PET_COLLAR`, feeding and hunger, pet inventory and the pet-only equipment slots, pet skills, summon points, mount/dismount, and persistence in `pets` / `character_pet_skills_save` / `character_summons` / `character_summon_skills_save`. Carry over the two bridge-relevant traps the Java notes record: a stored servitor row blocks every later summon for a clientless character, and a summon's reagent must be topped up or the cast dies inside the condition with nothing reported. Docs: `15-pets-and-summons`.

**M10 — PvP, PK and duel.** PvP flag with its timer task, karma set/decay/threshold and the chaotic transition, kill handling, karma loss data, duel manager and its packets, the PvP-relevant zone behaviour, anti-feed and dual-box checks, and the PvP custom configs in scope (announce, reward item, title colour). Docs: `16-pvp-and-pk`.

**M11 — Olympiad.** The period/cycle scheduler, registration queues, game-task slots and state machine, the normal / classed / non-classed / teams game modes, the stadium zone and the four arena instance templates, spectating, the hero system and its diary, and `olympiad_*` / `heroes*` persistence. Registration and status go through voiced commands and `//olympiad` admin commands instead of the arena NPC. Docs: `17-olympiad`.

**M12 — Administration through the client.** The 11 handler registries (admin, voiced, user, bypass, chat, item, action click / shift-click, target, punishment, community board), the 10 access levels from `AccessLevels.xml` with their per-level permissions, and command→level binding from `AdminCommands.xml`. Note the reference mismatch to fix rather than copy: 892 registered `admin_*` strings against 469 XML entries, so undeclared commands fall through the lookup — the C# port should fail the build or log loudly on an unbound command. Port the ~40 handlers that apply to this scope (`AdminAdmin`, `AdminMenu`, `AdminHelp`, `AdminHtml`, `AdminEditChar`, `AdminEffects`, `AdminSkill`, `AdminEnchant`, `AdminAugment`, `AdminCreateItem`, `AdminDestroyItems`, `AdminShop`, `AdminHeal`, `AdminRes`, `AdminKill`, `AdminInvul`, `AdminLevel`, `AdminExpSp`, `AdminTeleport`, `AdminGoto`, `AdminRecall`, `AdminSpawn`, `AdminSummon`, `AdminDelete`, `AdminTarget`, `AdminGm`, `AdminGmChat`, `AdminGmSpeed`, `AdminHide`, `AdminKick`, `AdminDisconnect`, `AdminOnline`, `AdminServerInfo`, `AdminShutdown`, `AdminReload`, `AdminAnnouncements`, `AdminMessages`, `AdminPunishment`, `AdminChangeAccessLevel`, `AdminZone`, `AdminDebug`, `AdminFightCalculator`, `AdminBuffs`, `AdminTransform`, `AdminRide`, `AdminInstance`); drop the siege, territory, manor, Gracia, Hellbound, 7-signs, quest and pathnode ones. Class change and noblesse via voiced commands backed by `ClassMaster.xml`. Keep `html/admin` (234 files) — the admin UI is HTML-driven. Docs: `18-administration`.

**M13 — gRPC training bridge.** Copy `proto/l2env.proto` **verbatim** and generate C# with `Grpc.Tools`; the contract must not drift, because `rl/python/` (its PPO stack, four-role party profiles, web monitor and `shared/l2env/client.py`) is expected to work against the C# server with no changes beyond the host. Reimplement the ten hand-written bridge classes (`RlBridge`, `RlConfig`, `L2EnvService`, `AgentRegistry`, `AgentFactory`, `AgentState`, `EpisodeManager`, `EventCollector`, `ObservationBuilder`, `ActionExecutor` — 2,125 LOC total; the other 81 Java files are generated protobuf). Preserve the documented semantics exactly, including the parts the Python side depends on: `Step` is global and drains events for *all* registered agents; an empty id list in `RemoveAgent`/`Reset` means every agent; `Reset` with `keep_buffs` strips only debuffs; `Reset` does not touch NPCs; damage events may arrive a tick late and are duplicated in PvP; agents are ordinary players flagged on-event so death penalty, exp loss and drops are off per character; the clientless-teleport fix (call the teleport-completion hook when there is no client, or every agent sticks outside the world after the first `Reset`) must be in from the start. Bind loopback only, bridge failures never block startup. Keep this the only project referencing `Grpc.*`. Docs: `21-grpc-training-bridge`, plus a porting-notes page listing the behaviours `rl/TRAINING.md` section 2.8 relies on.

**M14 — Hardening and release.** Flood protectors, secondary auth, shutdown coordinator with ordered persistence (bridge stopped before players are disconnected, while the scheduler and DB are still up), packet-debug logging, GM audit, startup report. Fill in the remaining opcode coverage for the packets the client exercises. Appendices: `appendix-a-client-packets`, `appendix-b-server-packets`, `appendix-c-combat-formulas`, `appendix-d-database-schema`, `glossary`. Then `README.md` at the repo root: what this is, requirements, database setup, `dotnet run --project src/L2.Host`, the merged config layout, the sandbox, how to point `rl/python` at it, and what was deliberately left out.

**Also at M0, not forgotten:** replace `.gitignore` — it is currently the GitHub **C** template with no `bin/`, `obj/`, `.vs/` or `*.user` entries, so the first build will show build output as untracked. Use the GitHub `VisualStudio` template.

## Critical reference files

| What | Where |
|---|---|
| Porting order, pitfalls, milestones | `docs/35-reimplementation-checklist.md` |
| Boot order and why | `docs/09-game-server-bootstrap.md` |
| Crypto and wire format | `docs/03-cryptography.md`, `docs/02-networking-engine.md` |
| Opcode tables | `docs/appendix-b-client-packets.md`, `appendix-c-server-packets.md`, and `java/.../network/{ClientPackets,ExClientPackets,ServerPackets}.java` |
| Combat formulas | `docs/appendix-d-combat-formulas.md`, `docs/17-combat-and-formulas.md`, `java/.../mechanics/stats/Formulas.java` |
| XML dialect (the hard part) | `java/.../util/{DocumentBase,DocumentSkill,DocumentItem}.java`, `dist/game/data/xsd/` |
| Schema | `docs/appendix-e-database-schema.md`, `dist/db_installer/sql/` |
| Bridge contract and its traps | `rl/proto/l2env.proto`, `rl/TRAINING.md` §2.8, `java/.../gameserver/rl/*.java` |
| Role → class map for the docs | `CLAUDE.md` in the reference repo |

## Verification

- **Unit tests.** Blowfish against known vectors at all three key lengths; the XOR checksum and XOR-pass round-trips; the game cipher round-trip including feedback; SHA-1+Base64 against a row from the existing `accounts` table; packet parse/serialize round-trips for the enter-world set; `Formulas` cases against the constants table in `appendix-d`; INI reader including section overrides and `GetIntArray`.
- **Loader tests.** Load the trimmed datapack and assert the counts (items, skills, NPC templates, hennas, pets, armour sets); assert every `<effect name>` and condition name in the data resolves in the compile-time registry — this is the regression test that catches content drift.
- **Integration.** `dotnet run --project src/L2.Host` starts both listeners and the loopback link in one command; a test harness walks login → server list → `PlayOk` → game connect → character select → enter world against the real schema.
- **Real client.** Connect a High Five client (protocol 267/268/271/273): create a character, confirm it spawns at 82512/148649/−3495, spawn a mob with an admin command, fight it, take and deal damage, equip and enchant an item, apply a henna, use soulshots, summon a pet, duel another character, run an Olympiad match, and exercise the admin menu.
- **Trainer parity — the decisive test.** Point the existing Python stack at the C# server unchanged: `python -m human.smoke_test` (expect a monster killed in a comparable tick count), then `python -m human.arena_loop`, then a short `python -m human.train_ppo` run. Check what `rl/TRAINING.md` says to check: `Stats.tracked_npcs` stays equal to the spawned count and `agents` to the party size across episodes (no leaks), `world_objects` does not grow, agents still move and attack *after* the first `Reset` (the clientless-teleport trap), and `algo.stop()` leaves zero agents. Diff observations field by field against a Java run for the same scene.
- **Side-by-side.** The Java server can run on a different port against the same database, so any behavioural question — a damage number, a buff duration, a packet byte — can be answered by running both and comparing.
