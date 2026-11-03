# Plan — C#/.NET 10 Lineage II High Five server (sandbox port of L2J Mobius CT 2.6)

## Context

The reference server is `c:\MyProjecs\l2J-Mobius-CT-2.6-HighFive\` — a refactored L2J Mobius CT 2.6 (High Five) fork: ~400k LOC of Java in `java/`, 306k LOC of runtime-compiled datapack scripts, 2,896 datapack XML files, 116 MySQL tables, and a custom gRPC "RL bridge" (`java/.../gameserver/rl` + `rl/`) that lets a Python PPO trainer drive four characters without a game client. That bridge is the live project: `rl/TRAINING.md` documents training series run against it, and `rl/python/` is a working trainer.

Paths that start with `ref:` in this document are paths **inside the reference repository**; bare `docs/`, `data/`, `src/` paths are this repository. The two trees share appendix letters, so an unprefixed `docs/appendix-d-...` would be ambiguous — always write `ref:docs/appendix-d-...` when the reference tree is meant.

Two things make this port tractable rather than a rewrite from scratch:

1. **The reference repo already contains a reimplementation spec.** `ref:docs/` holds 44 documents / 18,415 lines written specifically so "an experienced developer — or another model — can reimplement it in a different programming language": byte-level protocol and crypto, full opcode tables (`appendix-b/c`, 7,787 lines), combat formulas with constants (`appendix-d`), the complete database schema (`appendix-e`), the exact 17-section boot order (`09`), and an ordered porting checklist (`ref:docs/35-reimplementation-checklist.md`). The port follows that spec; the Java sources are the tie-breaker when the spec is silent.
2. **The datapack XML is the real asset** (20,892 items, 8,136 skills, 11,179 NPC templates, 180 hennas, 49 pets, 3,002 zones). Keeping its dialect byte-compatible means content ports unchanged and only the loaders are rewritten.

The goal is a **single .NET 10 program** that starts login + game together, serves a real Lineage II client and the existing Python trainer, and implements combat, equipment, enchanting, hennas, pets, shots and the training bridge inside **a small sandbox at Giran central square (82512, 148649, -3495)** — no open world, no quests, no service NPCs, no Kamael. English documentation is written in `docs/` alongside each milestone.

**Priority rule.** The decisive deliverable is the Python trainer running unchanged against the C# server. Everything the gRPC contract touches is mandatory and comes early; everything it does not touch (PvP/karma/duel, Olympiad, the long tail of admin commands) is optional and comes after the bridge passes parity. The contract touches more than the bridge project itself: `EquipItem`, `ItemGrant`, the `items`/`weapon_item_id` fields of `SelfState` and the `servitor_*` fields are contract surface, so the *minimal* item and servitor layers (M9a, M10a) are mandatory and precede the smoke test, while enchanting, hennas, warehouse, feeding and mounts (M9b, M10b) are client-demo features that may slip. See *Work breakdown* and *Optional, after parity*.

**Where the trainer actually runs.** The trainer does not use the Giran sandbox point. `ref:rl/python/human/smoke_test.py:79-81` and `ref:rl/python/human/arena_loop.py:34-36` default to `72300 / 81100 / −3474` (Timak Outpost) and put the party into a dynamic instance created at those coordinates, and the monster roster is fixed on the Python side — `npc_id` 20583, 20584, 20585, 20586, 20587, 22029, 22030 (`ref:rl/python/human/party_profile.py:83`). Consequences that are binding on this plan:

- the NPC trim filter **must** keep those templates;
- `SpawnNpc` accepts any `npc_id` in the ported data — the roster in `Custom/Sandbox.ini` is for admin commands only;
- the sandbox radius in `Custom/Sandbox.ini` constrains player and admin convenience only and is **never** enforced on the gRPC paths, otherwise "the trainer runs unchanged" is false;
- the world region grid, movement and AI must work at the Timak coordinates as well as at Giran.

## Scope decisions (confirmed)

- **One process, loopback link.** One host executable runs both servers as .NET hosted services. The inter-server link stays real TCP on `127.0.0.1:9014` with the original Blowfish framing, so the halves stay protocol-compatible and can be split across machines later. The login half starts first and the game half's link client retries with backoff until the handshake completes; neither half's failure may deadlock host startup, and a `--role login|game|both` switch keeps the two startable as separate processes (needed by the M2 exit criterion and by a later split).
- **Datapack: copy and trim** into this repo, original XML format preserved.
- **Kamael: removed** from playable data and code.
- **No service NPCs.** Guards are the only NPC type, implemented as a monster class. Class change, skill learning and server administration are reached through GM admin commands and player voiced chat commands.
- **Sandbox only, no global spawns.** `spawns/**` (187 files, 29,540 spawn points) is not ported and `SpawnData` is not implemented. Mobs appear only on demand — admin command or gRPC `SpawnNpc`.
- **Giran's peace zones are not loaded.** The sandbox point `(82512, 148649, -3495)` lies inside `giran_town_peace2` (`ref:dist/game/data/zones/peace.xml`, `minZ=-3598 maxZ=-1598`) and inside `TownZone` id 11020 (`ref:dist/game/data/zones/custom_town.xml`). A loaded `PeaceZone` there makes attacks and aggro impossible, which would void the M5, M7 and real-client exit criteria. So the trimmed `data/zones/` ships **no Giran `PeaceZone` entries**; `PeaceZone` is still implemented and tested against a zone of its own, and the Giran `TownZone` is kept only if a town-tagged sandbox is wanted (`TownZone` sets `ZoneId.TOWN` only — `ref:java/.../entity/zone/type/TownZone.java:59` — and does not block combat). A loader test asserts the start point is inside no loaded peace zone.
- **Party and dynamic instances are in scope, because the bridge contract requires them.** `ref:rl/proto/l2env.proto` exposes `FormParty`, `CreateInstance` and `DestroyInstance`, and `instance_id` is a field of `CreateAgentRequest` and `SpawnNpcRequest`; `ref:rl/python/shared/l2env/client.py:74` and `:83` call them. Quest-style scripted instances are still out of scope — only the dynamic instance world (id allocation, per-instance object isolation, teleport in/out, destruction) and the Party object with its affect scopes.
- **`CreateInstance(pvp=true)` is contract surface even though PvP is optional.** The flag is stored on the instance world and read by the damage path; with O1 not done it means "no peace restriction inside", not the PvP flag and karma machinery. Written down explicitly so the optional milestone cannot silently change the contract's meaning.

## Target stack and layout

.NET 10, C# 14, `nullable enable`, central package management (`Directory.Packages.props`). MySqlConnector + Dapper, Grpc.AspNetCore + Grpc.Tools, xUnit + FluentAssertions, Serilog behind `Microsoft.Extensions.Logging`. No ORM, no reflection-scanned plugin loading.

**Analyzer posture.** `TreatWarningsAsErrors` is on from M0 with an explicit, documented suppression list in `Directory.Build.props`. Nullability is enabled by the `<Nullable>` property per project (Commons and Network from M0) and, inside GameServer, by `#nullable enable` directives **per file** as each area is ported — there is no per-namespace switch in C#. Porting null-heavy Java under repo-wide strict nullability produces annotation churn that hides real bugs; the suppression list is reviewed at each milestone and shrinks over time.

```
L2.sln
src/
  L2.Commons/           INI reader, scheduler, crypto, DB access, utils
  L2.Network/           async socket framework, buffers, packet pipeline
  L2.LoginServer/       auth, session keys, game-server registry
  L2.GameServer/        world, actors, movement, combat, skills, items, AI, admin
  L2.GameServer.Rl/     gRPC bridge (only project referencing Grpc.*)
  L2.Host/              single entry point, hosts both servers (--role login|game|both)
  L2.Tools.DbInstaller/ schema installer
tests/
  L2.Commons.Tests/ L2.Network.Tests/ L2.LoginServer.Tests/ L2.GameServer.Tests/ L2.Integration.Tests/
config/                 merged .ini + .xml configuration (see below)
data/                   trimmed datapack
sql/                    schema, copied from ref:dist/db_installer/sql (keeps its game/ and login/ subdirectories)
proto/l2env.proto       copied verbatim from the Java repo
docs/                   English documentation
```

**Design posture.** The Java server is ~1,900 static singletons with a hand-ordered 300-line constructor. Do not reproduce that, and do not go to the opposite extreme either: infrastructure (config, DB, scheduler, logging, network) goes through `Microsoft.Extensions.DependencyInjection`; data registries and world managers are **interfaces registered as singletons but initialized explicitly in a written-out ordered bootstrap**, because the order in `ref:docs/09-game-server-bootstrap.md` *is* the dependency graph and hiding it inside lazy `getInstance()` equivalents is what makes the Java version fragile. Split the four god-objects at port time, not after: `Player` (15,413 LOC), `Creature` (7,611), `AttackableAI` (2,796), `Formulas` (2,180), plus `EffectList` (1,954).

**Documentation naming.** This repo's `docs/` uses **names without numbers** (`world-model.md`, `combat-and-formulas.md`, …). The reference repo's numbering is not mirrored, because its numbers mean different things (`09` is bootstrap there, `10` is the world model, `19` is items). Appendices keep the reference repo's exact letters: `appendix-a-protocol-notation`, `appendix-b-client-packets`, `appendix-c-server-packets`, `appendix-d-combat-formulas`, `appendix-e-database-schema` — and because the letters alone no longer disambiguate between the two trees, every citation of the reference tree carries the `ref:` prefix.

## Licensing

**Decided on 2026-11-03: option (b), a rewrite that keeps MIT. The rewrite started on 2026-11-03; its inventory and status are in `docs/licensing-rewrite.md`.** Not every reference file is MIT. Of the 165 effect scripts of `ref:dist/game/data/scripts/handlers/skill/effects/`,
126 carry the GNU General Public License header and 39 the MIT one, and the port marks all of its effect files MIT. In M7 the zone classes of
`ref:java/**/entity/zone/` (`ZoneType`, `ZoneForm`, `ZoneId`, `ZoneRegion`, `ZoneRespawn` and the zone types except `NoPvPZone`) and `DeleteHate.java`
were found to be GPL too, and `AttackStanceTaskManager.java` (the M5 attack flow) is GPL. The port's zone and effect files follow them with the MIT
header. Two ways out: (a) keep the GPL sources in the port, change their headers and `NOTICE` to say GPL-3, and accept that the repository is GPL-3
for those files; or (b) rewrite those parts from the spec in `ref:docs/` and the reference's behaviour, without copying the GPL code's structure, and
keep MIT. The headers stay until each file is rewritten.

**The scope, measured on 2026-11-03.** 90 port files cite a reference Java source whose header is GPL (77 distinct sources, checked against the
reference tree by their headers); the figure grew from the 68 files and 56 sources measured before M9b, M10a and M13, and counted by every
`Ported from` header rather than a sample. The list is by header, not a legal review. A rewrite from the
behaviour does not give a clean room in this repository: the port was written from these files, so what a rewrite can show is that the structure is not
copied and that the behaviour matches the tests. Whether that is enough is for a lawyer to judge. `docs/licensing-rewrite.md` holds the full list and the
order of work. Two files are rewritten so far: `src/L2.GameServer/Stats/ArmorSetFunc.cs` (from `FuncArmorSet.java`) and
`src/L2.GameServer/Stats/HennaFunc.cs` (from `FuncHenna.java`), each now a thin adapter over the port's own `PlayerInventory.ArmorSetBonus` and
`PlayerHennas.HennaBonus`; both carry the MIT header and their provenance note says "Reimplemented from the behaviour". The rest keep their headers
until their turn.
The files of M3e are not in the list: their reference
writers (`CharInfo`, `AbstractNpcInfo`, `DeleteObject`, `MoveToLocation`, `StopMove`, and for the second slice `Action`, `RequestTargetCanceld`,
`ActionFailed`, `MyTargetSelected`, `TargetSelected`, `TargetUnselected`, `StatusUpdate`, `PetInfo`, `NpcClick` and the `setTarget` of `Player.java`)
carry the MIT header, and each of them was checked against its header when the second slice was written. The third slice's sources are MIT as well:
`SpawnItem`, `DropItem`, `GetItem`, the `dropMe`, `pickupMe` and `sendInfo` of `Item.java`, `dropItem` of `Npc.java`, `doItemDrop` of
`Attackable.java`, `doPickupItem` and `doAutoLoot` of `Player.java`, `ItemClick.java` and `ItemsAutoDestroyTaskManager.java`.

M8 adds one more file under the GPL header: `proto/l2env.proto`, the reference's contract, copied verbatim as the plan requires. The GPL header is kept in the copy, and the `NOTICE` file says so. It belongs to the same decision. Under option (a) it stays as it is. Under option (b) the question is whether a copy of the contract can be kept under the MIT licence at all; that is for the decision to answer, not for the port.

M10a adds three more files that follow GPL reference files, under the same open decision: the servitor `src/L2.GameServer/Actors/Servitor.cs`
(from `ref:java/.../entity/actor/instance/Servitor.java`, GPL), the summon's storage in `MySqlCharacterStore` and `CharacterLoader` (from
`ref:java/.../data/sql/CharSummonTable.java`, GPL), and the Summon effect `src/L2.GameServer/Effects/Handlers/SummonEffects.cs` (from
`ref:dist/game/data/scripts/handlers/skill/effects/Summon.java`, GPL). They carry the MIT header, as the effect files do. The summon
(`Summon.java`), its intelligence (`SummonAI.java`) and the decay and the follow task managers are MIT in the reference, so their ports are
MIT without a question.

M9b adds one more file under the same open decision: `src/L2.GameServer/Items/Handlers/ItemSkills.cs` follows
`ref:dist/game/data/scripts/handlers/items/ItemSkillsTemplate.java`, which carries the GPL header, while the `ItemSkills.java` and `Elixir.java`
it extends are MIT. The port's file carries the MIT header, and `NOTICE` records it. The calculator handler
`src/L2.GameServer/Items/Handlers/Calculator.cs` follows `Calculator.java`, which also carries the GPL header; the dice handler follows the MIT
`RollingDice.java`. The calculator file carries the MIT header, and `NOTICE` records it under the same decision.

M9b adds three more under the same decision: `src/L2.GameServer/Clients/GameClientFreight.cs`, `PackageClientPackets.cs` and
`PackageServerPackets.cs` follow the GPL `RequestPackageSendableItemList.java`, `RequestPackageSend.java`, `PackageToList.java`,
`PackageSendableList.java` and the `package_deposit` half of `Freight.java`; and the release result in
`src/L2.GameServer/Clients/AttributeReleasePackets.cs` follows the GPL `ExBaseAttributeCancelResult.java`, while the window and the request are
MIT. The port's files carry the MIT header, and `NOTICE` records them.

The item reuse adds one more under the same decision: `ExUseSharedGroupItemPacket` in
`src/L2.GameServer/Clients/WorldServerPackets.cs` follows the GPL `network/serverpackets/ExUseSharedGroupItem.java`; the stamps and the use check
in `src/L2.GameServer/Actors/PlayerItemReuse.cs` follow the MIT `Creature.java`, `TimeStamp.java` and `UseItem.java`. `NOTICE` records it.

The armour-set attribute bonus adds one more under the same decision: `src/L2.GameServer/Stats/ArmorSetFunc.cs` follows
`ref:java/.../mechanics/stats/functions/formulas/FuncArmorSet.java`, which carries the GPL header; the set reader `src/L2.GameServer/Items/ArmorSetRules.cs`
follows the MIT `ArmorSetData.java` and `Player.java`. The port's files carry the MIT header, and `NOTICE` records it.

The warehouse command is one more file under the same decision: `src/L2.GameServer/Administration/AdminWarehouse.cs` follows
`ref:dist/game/data/scripts/handlers/bypass/npc/PrivateWarehouse.java`, which is MIT, and `Freight.java`, which carries the GPL header. The port's file
takes the command names and the behaviour, not the code, and carries the MIT header; `NOTICE` records it. The refund container in
`src/L2.GameServer/Items/Warehouse.cs` follows `entity/itemcontainer/PlayerRefund.java`, which carries the GPL header; the other containers in that file
follow MIT files. `NOTICE` records it too.

M13 adds the second password under the same open decision: `src/L2.GameServer/Security/SecondaryAuthConfig.cs`, `SecondaryAuthStore.cs` and
`SecondaryPasswordAuth.cs`, and `src/L2.GameServer/Clients/SecondaryAuthPackets.cs`, follow `data/xml/SecondaryAuthData.java`,
`security/SecondaryPasswordAuth.java` and the six `RequestEx2ndPassword*`/`Ex2ndPassword*` packets, which carry the GPL header. The reference's
`config/SecondaryAuth.xml` and `data/xsd/SecondaryAuth.xsd` are copied with the rest of the configuration and schemas. They carry the MIT header
of the port, pending the same decision; `NOTICE` records them.

The reference sources are MIT (`Copyright (c) 2013 L2jMobius`; the notice is in 1014 of the 1994 `ref:java/**/*.java` files), so a C# port is permitted. MIT requires the copyright notice to travel with substantial portions, and this is a line-by-line port: at M0 add a root `NOTICE` reproducing the L2jMobius MIT notice, state the derivation in `README.md` and `LICENSE`, and keep an attribution header in ported files whose structure follows a specific Java class. Note separately that MIT covers the L2jMobius code only — the datapack content and the client protocol derive from NCSoft's game data, which is why this repository stays private and ships no client files.

## Configuration merge

Java ships `ref:dist/login/config/` (5 `.ini`) and `ref:dist/game/config/` (23 `.ini` + 45 under `Custom/` + 9 XML + 2 txt). All five login files collide by name with game files. Merge into one `config/` tree:

- `Interface.ini` — byte-identical in both; one copy.
- `Database.ini` — one copy. Pool size is **not** inherited from either file: in a single process the two halves share one `MySqlDataSource`, so "keep the larger pool" is meaningless — `MaxPoolSize` is set explicitly and documented (start at 100 for `both`, per-role overrides allowed).
- `Network.ini`, `Threads.ini` — same keys, different values. One file with a `[Login]` / `[Game]` section override on top of shared defaults; the INI reader gains section support for exactly this. Accepted cost: these two files are no longer byte-diffable against the Java originals, so the porting notes record the key mapping.
- `Server.ini` — genuinely disjoint key sets. Split into `LoginServer.ini` and `GameServer.ini`, with the shared link port (`9014`) and `DatapackRoot` lifted into `Shared.ini`.
- Keep `General.ini`, `Player.ini`, `Rates.ini`, `NPC.ini`, `FloodProtector.ini`, `IdManager.ini`, `GeoEngine.ini`, `Development.ini`, `Feature.ini` and the `Custom/` subset that survives trimming. `PVP.ini` and `Olympiad.ini` come in only with their optional milestones. Drop the siege/territory/seven-signs/Gracia/coliseum/conquerable-hall configs.
- Add `Custom/Sandbox.ini`: start and respawn coordinates, sandbox radius (player and admin convenience only, never enforced on gRPC), the on-demand mob roster for admin commands, PvP mode.
- Keep `Custom/RlBridge.ini` verbatim — the Python side reads the same keys.
- `AccessLevels.xml`, `AdminCommands.xml`, `ClassMaster.xml`, `Scripts.xml` (as a handler allow-list rather than a compiler input), `default-ipconfig.xml`, `hexid.txt`, `chatfilter.txt` carry over.

## Datapack trim

Copy into `data/`, original format:

| Keep | Source | Size |
|---|---|---|
| items (weapons, armour, jewellery, shots, arrows/bolts, pet collars, enchant scrolls, tattoo items 485–496) | `ref:stats/items/**` | 15 MB, 20,892 items |
| skills | `ref:stats/skills/**` | 15 MB, 8,136 skills |
| NPC templates — monsters, raid bosses, guards, pets, servitors only (Mobius types `Monster`, `RaidBoss`, `GrandBoss`, `Guard`, `Pet`, `BabyPet`, `Servitor`; `Chest`, `FeedableBeast`, `TamedBeast`, `FestivalMonster` dropped; a template named in a kept one's `<minions>` is kept too); the trainer roster (20583–20587, 22029, 22030) asserted present | `ref:stats/npcs/**` filtered | 16.6 MB of 27 MB |
| players: classList, templates, skillTrees, experience, experienceLoss, initialEquipment, initialShortcuts | `ref:stats/players/**` | 4.5 MB |
| hennas (the real "tattoo" mechanic), statBonus, hitConditionBonus, enchantHPBonus, armorsets | `ref:stats/*.xml`, `ref:stats/armorsets/` | 1 MB |
| pets | `ref:stats/pets/`, `PetSkillData.xml` | 3.4 MB |
| enchanting | `EnchantItem*.xml`, `EnchantSkillGroups.xml` | 100 KB |
| players support | `CategoryData.xml`, `SkillLearn.xml`, `LevelUpCrystalData.xml` | 240 KB |
| sandbox zones: `PeaceZone` (no Giran entries), `ArenaZone`, `NoPvPZone`, `TownZone` (no 11020), `DamageZone`, `EffectZone`, `ConditionZone`, `NoRestartZone`, `BossZone`, `RespawnZone` | subset of `ref:zones/` | 0.66 MB |
| respawn points (`MapRegion`, needed by the M3d respawn resolver) | `ref:mapregion/` except `kamael_town.xml` | 0.09 MB |
| admin + common HTML | `ref:html/{admin,common}` | ~1.3 MB |
| XSD schemas (authoritative field spec for the C# loaders) | `ref:xsd/` | reference |

`instances/Olympiad/` and `ref:html/olympiad` come in only with the optional Olympiad milestone. `karmaLoss.xml` comes in with O1, together with the rest of the karma data.

Dropped: `spawns/**`, `scripts/quests/**`, `scripts/ai/**`, `village_master/`, `multisell/`, `buylists/`, `teleporters/`, `augmentation/`, `transformations/`, `cubics/`, `fishing/`, `Doors.xml`, `Routes.xml`, `Recipes.xml`, `lang/`, the non-Olympiad `instances/**`, `html/petmanager` and `html/observation` (their owning NPCs are `Folk` and are not ported, so the HTML would be dead), and ~3,000 dialogue HTML files. `geodata/` ships empty in the reference repo (`ref:dist/game/data/geodata/` holds only `Readme.txt`), so line of sight stays permissive — unchanged behaviour, and the sandbox is flat. Accepted consequence: inside Giran's buildings and on its stairs the server's Z can disagree with the client's and mobs path through walls, so the movement exit criterion is stated for open ground only.

**Kamael removal.** Drop class ids 123–136 from the class enum and `classList.xml`, delete their skill trees and templates, remove the 13 Kamael `CategoryType` members and `kamael_town` map region, and drop `AllowKamael`. One nuance to accept deliberately: `races="KAMAEL"` appears as a *restriction* attribute across 88 datapack files (52 of them under `stats/items`). Keep `Race.Kamael` in the race enum as a non-playable value so those files parse unchanged, rather than scrubbing them. The race is unreachable from character creation, class change and skill trees, which is what "not ported" means in practice. A follow-up script can delete the Kamael-only items if you want them gone from the data too. The trim also strips the Kamael class ids from `hennaList.xml`, `SkillLearn.xml` and `CategoryData.xml`, and drops the groups that end up with no class (see `docs/datapack-trim.md`).

## Database

**Each server gets its own schema.** The C# server runs against a copy of `l2jmobiush5` (default name `l2jmobiush5_cs`); the Java reference keeps `l2jmobiush5` and stays usable as the oracle. This is not a preference: each server runs its own `IdManager`/`IdAllocator` with a startup cleanup pass over the same `characters` and `items` tables, so one shared database means colliding object ids and overwritten rows. The schema itself is unchanged — no migrations, no ORM mapping layer.

Order of operations, documented in `docs/database.md`: dump `l2jmobiush5` → restore it as the C# schema → run the Kamael reassignment script **in the copy only**. `ref:dist/db_installer/sql/` is copied into `sql/` for fresh installs, keeping its `game/` and `login/` subdirectories.

**Note a doc/config discrepancy and follow the config.** `ref:docs/35-reimplementation-checklist.md` states that login and game are separate schemas installed separately, but both shipped `Database.ini` files point at one database. The deployed reality wins: one schema, one connection string. The installer still applies the two SQL subdirectories in order.

**Schema drift (found in M0).** The reference database predates `ref:dist/db_installer/sql`: 7 of the 10 indexes that the shipped SQL declares are absent from `l2jmobiush5`. The C# copy follows the reference, so `existing` mode reports the missing indexes and never creates them; a fresh install creates all 10. Recorded in `docs/database.md`.

**Kamael characters.** Removing class ids 123–136 breaks any character holding them, so the installer reports `SELECT COUNT(*) FROM characters WHERE classid BETWEEN 123 AND 136` (and the same for `base_class`, and `character_subclasses.class_id`) and refuses to start the game server until those rows are deleted or reassigned by an operator-run script shipped in `sql/`. That check and that script touch the C# schema only; the oracle's data is never modified.

Port only the tables the scope touches: `accounts`, `account_data`, `accounts_ipauth`, `gameservers`, `characters` + the `character_*` satellites in scope (skills, skills_save, shortcuts, hennas, subclasses, variables, item_reuse_save, pet_skills_save, summons, summon_skills_save), `items`, `item_attributes`, `item_elementals`, `item_variables`, `pets`, `punishments`, `global_variables`, `announcements`. `olympiad_*`, `heroes`, `heroes_diary` come in with the optional Olympiad milestone. Leave the siege/clan-hall/seven-signs/fishing/auction tables in the schema, unused.

Access layer: `IDbConnectionFactory` over `MySqlDataSource` (ADO.NET pools by connection string — there is no Hikari to port), Dapper for mapping, SQL kept as `const string` next to its owner, mirroring the Java idiom so the two can be diffed.

## Work breakdown

Milestones are ordered by dependency. Each one ends with its documentation page(s) **and** a stated exit criterion — a test that is green or a behaviour visible in the client or the trainer. "Docs written" is not an exit criterion on its own. No milestone's exit criterion may depend on a later milestone's code; that invariant is re-checked whenever this plan is edited.

**M0 — Foundation.** Solution, projects, analyzers, central packages. `IniConfigReader` with typed getters, defaults, `GetIntArray(delimiter)`, `GetEnum`, `GetDuration` and section overrides. Logging. `IScheduler` (`Schedule`, `ScheduleAtFixedRate`, `Execute`) over `System.Threading` with a high-priority queue, replacing `commons/threads/ThreadPool`. `IDbConnectionFactory`. `IdAllocator` (bitset + startup DB cleanup). Config merge performed. `.gitignore` replaced — it is currently the GitHub **C** template with no `bin/`, `obj/`, `.vs/` or `*.user` entries, so the first build would show build output as untracked; use the GitHub `VisualStudio` template. `NOTICE` and licensing statement added. DB installer, schema copy and the Kamael preflight. **CI from day one:** a workflow that builds, runs unit tests, starts a MySQL service container, applies `sql/` to a throwaway schema, and carries a job (initially skipped) with Python 3.12 and `ref:rl/python/requirements.txt` ready to run the loader tests and, from M10 on, the smoke test.
*Exit:* `dotnet build` clean with the documented suppression list; INI reader tests (section overrides, `GetIntArray`) green; installer runs against a fresh schema and against the restored copy; CI green on a push.
*Docs:* `overview`, `solution-layout`, `configuration`, `database`, `ci`.

**M1 — Crypto and network framework.** Blowfish-ECB with *variable* key length (16 / 22 / 40 bytes — the Java code is explicit that 16 must not be hard-coded), XOR-of-dwords checksum, the XOR-pass obfuscator (loop from byte 4 to size−8, key written at size−8), the login cipher with its pre-generated pool of twenty session keys, and the game cipher (rolling 16-byte XOR *with ciphertext feedback* on bytes 8–11 — `raw ^ key[i & 15]` alone will not interoperate; disabled in the shipped config but implemented). SHA-1 + Base64 passwords. RSA/ECB/NoPadding with the scrambled modulus. Network: `ConnectionListener` on `Socket.AcceptAsync`, per-connection read loop over `System.IO.Pipelines` with the 2-byte little-endian length prefix (max 65,533; `dataSize <= 0` is a keep-alive), `ArrayPool<byte>` buffers with `BinaryPrimitives` little-endian accessors, parse-on-IO / execute-on-worker split via a bounded `Channel`, and per-connection independent writer loops — deliberately *not* reproducing the Java global `PENDING_CLIENTS` fair-send queue, which is a contention point whose only observable effect is write ordering across clients.
*Exit:* Blowfish known-answer vectors at all three key lengths, checksum and XOR-pass round-trips, game-cipher round-trip including feedback, and the transport checks on real loopback sockets: a frame split across segments, keep-alives, per-client order, backpressure, drop rule, `Close` delivering its last packet, and the login cipher wrapping the first packet. SHA-1+Base64 is checked against the SHA-1 vectors and the reference's output; the format of the real rows in the `accounts` table of the C# schema is checked by `AccountPasswordTests` (on 2 rows, both 28-character Base64, when run against MariaDB). A stored hash cannot give its value without the password, so a value check against a real row needs a known password, which M1 does not have.
*Docs:* `networking`, `cryptography`.

*Implementation notes (M1):* `Connection` and `Client` are one class (`Client<TClient>`), and there is no `IPacketHandler`: each protocol overrides `Client.ParsePacket`. The per-client order of packets is an intentional departure from the reference (see `docs/networking.md`). The two defects in `ref:docs/` (the keep-alive header, the padding rule) are recorded in `docs/networking.md` and `docs/cryptography.md`; the checksum's loop bound is not a defect for the offsets the protocol uses (see `docs/cryptography.md`).

**M2 — Login server and inter-server link.** Boot sequence, RSA key pool, `Connected → AuthedGg → AuthedLogin` state machine, the 6 client opcodes and 11 server opcodes, account auto-create, failed-login IP banning, four-int session keys, `servername.xml`, the `gameservers` table. Then the link: blocking-socket codec, `InitLS → BlowFishKey → GameServerAuth → AuthResponse` handshake, and the 12 runtime packets. Startup contract: hosted-service order inside `both`, link-client retry with backoff, documented behaviour when one half is down.
*Exit:* a real client reaches the server list and `PlayOk`; started as two processes (`--role login`, `--role game`) the link completes its handshake and the game process is restarted while the login process stays up; in `both` mode, dropping and re-establishing the link without restarting the host recovers with no manual steps.
*Docs:* `login-server`, `interserver-protocol`.

*Implementation notes (M2):* The reference's client protocol has four client packets and eight server packets. Opcodes `0x0E`
and `0x0F` are declared without a parser, so the port ignores them as the reference does. The link carries nine runtime packets
from the game half (`SendMail` is read and dropped) and four from the login half, after the three handshake packets; the "12
runtime packets" count in the checklist does not match the code. After `BlowFishKey` both halves use the new key in both
directions. A banned address is disconnected before `Init`, because a `LoginFail` before `Init` uses up the static phase of
the login cipher (see `docs/login-server.md`). `LoginFail` does not close a connection, as in the reference. The game half
waits 1 to 30 seconds between attempts; the reference waits 5. The link's `ServerStatus` age is attribute `0x06` on both
sides; the reference's game half sends `0x05` (see `docs/interserver-protocol.md`). The reference's documentation of `ServerStatus`
and of the unknown-id registration disagrees with its code in two places; the code is followed.

**M3 — Game bootstrap, world model, instances, game time, movement, enter world.** Five sub-steps, each independently testable:

- **M3a — Bootstrap and world.** The ordered bootstrap, trimmed to the sections in scope, network bound last. `WorldObject → Creature → Playable → Player/Summon` and `Creature → Npc → Attackable`; the 2048×2048 region grid **in three dimensions** (3×3×3 neighbourhood, not 3×3) with activation propagated from any playable object.
- **M3b — Dynamic instances.** `InstanceWorld` + `IInstanceManager`: id allocation, per-instance object isolation in the region grid (visibility and broadcast never cross instances), teleport in and out, destruction with eviction, the documented meaning of the `pvp` flag, and `instanceId` threaded through object construction, spawning and broadcasts from the start. Required by `CreateInstance`/`DestroyInstance` and by the `instance_id` field in `CreateAgentRequest`/`SpawnNpcRequest`; retrofitting instance awareness into the world model later is a rewrite, which is why it is here and not in a late milestone.
- **M3c — Game time and movement.** `GameTimeTaskManager` first: it is not a day/night decoration but the tick source for movement integration and AI timeouts (`ref:java/.../ai/AbstractAI.java:214`, `ref:java/.../ai/AttackableAI.java:355`) and the backing for the `night` condition used by skill data — so it is ported even though the day/night *spawn* managers are not. Then `MoveToLocation`, `StopMove`, `ValidatePosition`, heading, per-tick position integration from move speed, arrival detection and the move-to-pawn/chase offset used by AI, plus `GeoEngine` in its permissive no-geodata mode. The RL action space is `MoveTo`/`MoveRelative`, so movement is a first-class subsystem with its own tests, not a side effect of packet handling.
- **M3d — Enter world.** `Player` load/save, character select and create, death/revive/respawn (death state, `Revive`, the map-region respawn resolver, resurrection request flow), and client packet dispatch: the three-level table (u8 opcode → `0xD0` + u16 → `0x51` + i32 sub-id) and `0xFE` outbound with extended opcode `0x00` written as a bare `0xFE`, gated by connection state. Includes the **minimal item layer** enter-world cannot do without — `ItemTemplate` loading for the ids in use, an `ItemContainer`/paperdoll skeleton and `initialEquipment` — because `CharSelectInfo`, `UserInfo` and `ItemList` all carry worn items; the full item model is M9. Start with the ~60 packets enter-world needs; the full tables come in later milestones. **Unknown and unsupported client packets are logged once per opcode and ignored — never fatal, never a disconnect:** a real High Five client sends packets for the dropped subsystems (quest list, friends, clan, multisell, buylist, fishing, macros), and `docs/game-network-protocol.md` lists which of them must nevertheless be answered for the client not to hang. Protocol versions 267/268/271/273 are handled in one place — a check at `ProtocolVersion` packet time that records the client build on the connection and is consulted by the few packets that differ.
- **M3e — Visibility.** The packets that show other objects and the region switch that sends them: `CharInfo`, `NpcInfo`, `DeleteObject`, the server's `MoveToLocation` and `StopMove`, sent to the characters that see the object through the 27 regions around it and the instance filter (`World/WorldVisibility.cs`; see `docs/visibility.md`). The second slice adds the servitor (`PetInfo` to its owner, `SummonInfo` to the others), the target packets `Action` and `RequestTargetCanceld` with `ActionFailed`, `MyTargetSelected`, `TargetSelected` and `TargetUnselected`, and the `StatusUpdate` of a target's HP. The third slice adds the items on the ground: a monster's death drop laid near the corpse (or put into the killer's inventory when the automatic looting is on), `SpawnItem`, `DropItem` and `GetItem`, the pickup by a click that walks the character to the item, and the removal of an item whose `AutoDestroyDroppedItemAfter` time has passed. The fourth slice adds the attack packets: `Attack` with the decided hit (the damage, the flags of the miss, the critical, the shield and the soulshot, and the two points), sent to the attacker and the characters that see it when the attack starts, and `AutoAttackStart`/`AutoAttackStop`, sent when the first blow lands and when the intelligence leaves the attack or the creature dies. Not done: the second hit of a dual, fist or pole attack, the reference's 15-second stance task, the skill packets, and the pets. *Exit:* a real client sees the characters and the monsters near it, sees a monster walk and stop, and sees it vanish when it decays; it kills a monster, sees its drop on the ground and picks it up; the layout tests of the packets pass. The real-client check is not run, and the trainer's `smoke_test` has not been run against this slice. The layout tests are written from the reference writers, not from a run of the Java oracle.

*Implementation notes (M3e):* The first slice (characters, NPCs, the walk and the stop) and the second (the servitor, the target and the status) are in code, and `docs/visibility.md` describes both. The second slice changes three things of the first, and the reasons are in that page. The walker is told its own walk and stop, because the reference's broadcast reaches the player it is sent from (`Player.broadcastPacket`); the first slice had left the walker out. A click follows the reference's `NpcClick`: the first click selects, and a second click on an attackable creature starts the attack through `PlayerAi`. `PlayerAi` had thought only for the bridge's agents, and now also thinks for the characters a client drives, and a walk the client asks for cancels the attack. The `StatusUpdate` of a creature goes to its status listeners on every change of its HP; the reference sends it only when the bar moves. The servitor's packets are `PetInfo` (the summon type one, the owner's name as the title) and `SummonInfo`, which the reference's `AbstractNpcInfo` defines as a nested class; the plan's name `SummonInfo` is the reference's name for the second.
*Ground items (the third slice):* a monster's drop is rolled by `Attackable` and then given to the killer, or laid near its corpse as a `GroundItem`, as the reference's `doItemDrop` does. `ItemSettings` now reads `DisableMonsterDrops` and `RateExtractable` of `Rates.ini`, `AutoLoot`, `AutoLootRaids`, `AutoLootHerbs`, `FreightPrice` and `MaximumFreightSlots` of `Player.ini`, and `AutoDestroyDroppedItemAfter` and `MultipleItemDrop` of `General.ini`; the shipped `config/Rates.ini` of the port sets `DisableMonsterDrops = False` (the reference ships `True`), because the sandbox shows the drop and the pickup, and a training run that must not litter the ground can turn it back on or turn on `AutoLoot`. The item on the ground is a `WorldObject` in the monster's instance, so visibility, the instance filter and `DeleteObject` treat it as any other object; `GroundItemTaskManager` removes it when its time has passed. A click walks the character to it through the pickup intention of `PlayerAi` and `Player.PickUp` adds it to the inventory with `GetItem` to the characters that see it and `InventoryUpdate` to the picker. The reference's drop protection, its one-item-per-point rule of `MultipleItemDrop`, its `AutoLootItemIds` list and its drop rates, level gap and occurrence limit are not ported, and the differences are listed in `docs/visibility.md`.
The M7 exit criterion ("a monster dies with drops") can now pass as written, though its real-client half is still not run. The trainer's runs are affected by the enabled drops: with `AutoLoot` off an `arena_loop` leaves items on the ground until their 600 seconds pass, so a parity run that compares `Stats.world_objects` must either turn `DisableMonsterDrops` back on (in both the port and the oracle) or turn `AutoLoot` on.
*The attack packets (the fourth slice):* `AttackFlow.Start` now broadcasts `Attack` (`0x33`) to the attacker's own client and to the characters that see it,
with the hit it has just decided: the target, the damage, the flags the reference's `Hit` packs (the soulshot with the weapon's grade, the critical, the
shield and the miss) and the two points. The first blow that lands starts the automatic attack of the attacker and of its target, and a character a blow
missed starts its own, as the reference's `onHitTimer` does; `AutoAttackStart` (`0x25`) is sent once to the creature's own client and the characters that
see it. Leaving the attack intention (`AbstractAi.SetIntention`) and a death send `AutoAttackStop` (`0x26`). The grade of the soulshot's flags is the weapon's, with S80 and S84 folded into S as the reference's `getCrystalTypePlus` folds them, so the port's `ItemGrade` gives the same number; an attack carries one hit, where the reference's dual, fist and pole attacks carry a
second; and the reference's 15-second stance task, which sends another stop after a character's last attack, is not written, because the port keeps the
stance as a timestamp and has no task for it. The new tests are `AttackPacketTests` (the bytes of the three packets) and six cases of `AttackFlowTests`
(the broadcast to the attacker and to the watchers and not out of view, the automatic attack of the attacker and the target on a hit, of a character on a
miss, the stop when the intelligence leaves the attack, and the stop on death). `docs/visibility.md` describes all of it; its table had given `Attack`
the opcode `0x05`, which is `SpawnItem`'s, and now gives `0x33`.
The build is clean with `-warnaserror`, and the suite passes: GameServer 1,148 tests, Integration 204 tests (177 pass and 27 are skipped without `L2_TEST_MYSQL`; its new cases are the loopback `TargetClientTests`), Commons 143, Network 74, LoginServer 40, Rl 6 — 1,588 pass and 27 are skipped without the database. Not run: the trainer's `smoke_test`, the Java-oracle parity of `tools/parity` (the collision radius of the NPCs, fixed before this slice, can move the parity's ticks to kill, and that must be checked against the oracle first), and the real client.
- **Sandbox start point:** 82512 / 148649 / −3495 applied at creation, at respawn and on `//restart`, for every character regardless of race.

*Exit:* a real client creates a character, enters the world at the sandbox point, walks over open ground with the server's position matching the client's, dies and respawns at the same point; an object spawned into an instance is invisible from the main world and vice versa; the start point is inside no loaded peace zone (asserted test); packet parse/serialize round-trip tests for the enter-world set green.
*Docs:* `bootstrap`, `world-model`, `instances`, `game-time`, `movement`, `game-network-protocol`, `visibility`.

*Implementation notes (M3, through M3c):* The section says "five sub-steps" and lists four; the four are built. M3a to M3c are on
`m3-game-world`. M3d has its first part (the client listener, the protocol check, the play request and the dispatch table; see
`docs/game-network-protocol.md`); the character list, its selection and its deletion are done in its second part, and the character creation in its third. The enter world, the minimal items, the death, the village restart and the walk are the fourth part; the return to the selection and the kick are the fifth; the stats of M5 and the items of M9a follow. The creation loads the level-up table of the player templates and the attribute bonus table, which give the maximum HP, MP and CP of a new character; the stat derivation in full comes with M5. The starting equipment, skills and shortcuts are not written yet. The trimmed datapack is in `data/`, tracked in commit `e099a85` (see `docs/datapack-trim.md`). The grid is built on first use rather than at start-up. Visibility is a query over the 27 regions with an
instance filter, and the instance id is a parameter of spawning from the start. The instance is the engine's data object; the script facade
is not ported, and neither are the templates, the timers or the re-entry store. Movement is a straight line with no geodata, so the
`GeoEngine` of M3c is not a class yet: the geodata branches are not ported, and path-finding waits for the geodata. The trimmed datapack is in
`data/`, so the item layer and the character templates of M3d can load from it.

**M4 — Datapack loaders.** Two sub-steps:

- **M4a — The XML dialect.** `IXmlReader` equivalent on `XDocument` with typed attribute helpers and XSD validation, then the three files that gate all content: the shared func/condition parser (`ref:DocumentBase`, 1,807 LOC — add/sub/mul/div/set/share/enchant/enchanthp funcs plus `and/or/not/player/target/using/game` condition trees over ~90 string cases), the skill parser (`ref:DocumentSkill`, 1,918) and the item parser (`ref:DocumentItem`). This is the single riskiest body of work in the port and it gets explicit schedule slack.
- **M4b — Registries.** Items, skills, skill trees, NPC templates, player templates, class list, experience, hennas, armour sets, pets, enchant data, categories. The 88 condition classes and the 165 effect names are **registered by a hand-written compile-time table, not reflection** — one table mapping the XML name to a constructor, so a missing *name* is a build error instead of a silent content failure. At M4 most entries are **registered stubs**: the name resolves and the table compiles, while the handler throws `NotSupportedException` until its wave lands in M6c/M6d. The resolution test therefore checks names, and a separate counter tracks how many are still stubs.

*Exit:* the trimmed datapack loads with the expected counts asserted (items, skills, NPC templates, hennas, pets, armour sets), the trainer's roster ids resolve, and every `<effect name>` and condition name present in the data resolves in the table (stub or real). This is the regression test that catches content drift; it runs in CI from here on.
*Docs:* `data-layer`.

*Implementation notes (M4):* The XML reader is `L2.Commons.Xml`: `DatapackXml` loads a file and checks it against the schema it names, and `XmlElementExtensions` reads its attributes. All 731 datapack files that name a schema pass. A file that fails its schema is refused, where the reference logs the error and goes on; `data/servername.xsd` is copied beside `servername.xml`. The shared parser is `L2.GameServer.Documents.DocumentBase`, with `SkillDocument` and `ItemDocument` on top of it, the effect and condition trees, and the two name registries (`EffectRegistry`, `ConditionRegistry`); the registries of M4b are `L2.GameServer.Data.DatapackRegistries`. Effects and conditions keep their names and values as the datapack writes them, and every registry entry is a stub until its handler wave lands. The exit counts are 19,200 items, 8,144 skills (8,136 in the base files, the figure above), 65,965 skill levels, 5,310 NPC templates, 180 hennas, 49 pets, 204 armour sets, 170 categories and 228 skill trees. The figure of 20,892 items above is not reproduced: the datapack holds 19,200 distinct items (see `docs/data-layer.md`). Stat names stay text until the Stat enum of M5.

**M5 — Stats and combat.** The 127-member `Stat` enum with its XML keys, `Calculator` (ordered function list per stat, cached as function sets rather than values), the generic funcs and the 18 hard-coded formula funcs, base-stat tables. Then `Formulas`: physical / magical / blow / backstab / mana damage, crit and magic crit, hit-miss, shield block (failed / succeed / perfect), attack break, attack and cast speed, HP/MP/CP regeneration, element and trait bonuses. Bow and crossbow attacks with ammunition consumption belong to the attack flow here, not to an afterthought — the trainer's roster includes archers and agents receive arrows as `consumable` grants. Effect-success, trait resistance and anything else reading abnormal state is written against the `EffectList` interface introduced in M6a and covered with fakes at M5; it is only *exercised* at M6a. (Karma gain and loss move to the optional PvP milestone.) `ref:docs/appendix-d-combat-formulas.md` plus the constants table in `ref:docs/17-combat-and-formulas.md` are the spec — port the constants verbatim (base 76, crit additive 77, magic scale 91, hit bounds 200..980/1000, soulshot ×2, blessed spiritshot ×4, blow soulshot 1.458, position 1.2/1.1/1.0, magic crit 2.5 PvP / 3 PvE). Attack flow: `DoAttack` → attack-type switch → hit task → `OnHitTimer` → `ReduceCurrentHp` → status layer; casting via magic-use tasks; attack-stance and the other task managers in scope. Shot state (`SoulShots`, `SpiritShots`, `BlessedSpiritShots`) on `Creature`.
*Exit:* `Formulas` unit cases reproduce the numbers in the appendix's worked examples; in the client, a character trades hits with a spawned mob and the damage distribution matches a Java run of the same scene within the tolerance defined in *Verification*.
*Docs:* `combat-and-formulas`.

*Implementation notes (M5):* The statistics are `L2.GameServer.Stats.Stat` (127 members, in the reference's order) with `StatNames` for the datapack names. A creature has `CreatureStats`, one immutable calculator per statistic, and the standard set of a monster without skills is shared, as the reference shares it. The base values come from `NpcBaseStats` (the monster's `stats` block) and `PlayerBaseStats` (the class template and the level-up table, which now carry the attack, the defence, the regeneration and the attack class). The formulas are `Formulas` as pure functions, and `AttackFlow` decides an attack at its start and lands the hit at its tick, the owner calling `Tick`. Three parts of the plan are deferred with reasons in the docs: the enchant and henna curves and the worn-armour part of the defence (the items of M9a and M9b), the casting and the effect list (M6a), and the sieges and festivals (not ported). The attack stance and the attack timers are state read against the game tick, not task managers. The exit criterion of the formulas is tested with the reference's expressions evaluated for fixed inputs, because appendix-d has no worked examples with numbers; the real-client trade of hits is not run. `UserInfo` now sends the calculated speeds and vitals, so the speeds include the dexterity multiplier, as the reference sends them.

**M6 — Skills and effects.** Four sub-steps, because this is the largest single body of ported code:

- **M6a — Core.** `Skill` (77 fields), effect scopes, the 38 target types / 15 affect scopes / 10 affect objects, `EffectList` with stacking, abnormal types and slot limits, buff duration and finish tasks, channelized skills, skill enchant groups.
- **M6b — Party.** The `Party` object (membership, leader, join/leave/disband, loot and exp distribution rules in scope, party broadcast) and the party-scoped affect scopes `PARTY`/`PARTY_PLEDGE`. Required by `rpc FormParty` and by every party buff the four-role trainer profiles use; the affect-scope table of M6a cannot be completed without it.
- **M6c — Target handlers.** The 34 target handlers from `ref:scripts/handlers/target/**`.
- **M6d — Effect handlers.** The 165 effect handlers from `ref:scripts/handlers/effect/**`, ported in waves ordered by how many skills reference them, so the common ones are usable early. The effects the four trainer profiles and the Timak/Ragna roster need (buffs, heals, root, slow, Aura Burn, summon) are in the first wave.

Skill learning without trainers: auto-learn on level-up **and at character creation when an agent is created directly at a level**, plus a `.learnskills` voiced command — `CreateAgentRequest.level` means skills must be granted without a level-up event ever firing.
*Exit:* per wave, the M4b resolution test stays green and the stub counter drops; the skills of the four trainer roles cast end-to-end in the client with correct effect duration and stacking; a party buff lands on all members.
*Docs:* `skills-effects-conditions`, `party`.

*Implementation notes (M6a):* The skill is `L2.GameServer.Skills.Skill`, built from a datapack level when it is needed. Its effects are created when they are first applied, so the 165 stubs do not stop the datapack from loading and a skill whose effect has no handler still reads. The effect list is `EffectList`, with a `BuffInfo` per skill on each creature, and `EffectTaskManager` runs the timers on the game tick. The static part of each handler (its type, its flags and whether it is instant) is `EffectCatalogue`, generated from the reference's overrides: 61 types, 24 flag sets and 101 instant classes. The counts the plan gave for the target types, the affect scopes and the affect objects were wrong: the reference has 38, 15 and 10, which the code uses. Deferred with their reasons in `docs/skills-effects-conditions.md`: casting and channelling (they resolve their targets with M6c), the target handlers (M6c), the effect handlers and the conditions (M6c and M6d), enchanting (M9b), the skill trees and the hero, Grand Master and clan flags, the packets, and the per-skill protection map of `isInvulAgainst`. The effect count of M4's registry does not change in M6a, because no handler lands in this part.

*Implementation notes (M6b):* The party is `L2.GameServer.Groups.Party`. Its rules are pure functions in `PartyRewards` (the bonus by size, the cutoffs, the split of the experience and SP by squared levels, the split of the adena), and its settings are `PartySettings`, read from `Player.ini` and `Rates.ini` and held by `WorldRegistry.Parties`. It reports each change to a listener as a `PartyNotice`; the packets that show the notices are not written. The plan asked for the affect scopes `PARTY` and `PARTY_PLEDGE`. The reference reads `PARTY` in one place only, its NPC buffers, and never reads `PARTY_PLEDGE`, so `PartyScope` resolves `PARTY` and `PARTY_PLEDGE` waits for the target handlers of M6c. The shipped `RatePartyXp` is 0, so a party of two or more shares no experience; the port keeps the shipped value, and `PartyConfigTests` records it. Deferred with their reasons in `docs/party.md`: the party packets and requests, the item and adena into the inventory (M9a), the experience and the level-up of a member, the servitor's penalty (M10a), the vitality, the premium rates, and the command channel, the dimensional rift, the duel, the festival and the party-match rooms.

*Implementation notes (M6c):* The 34 handlers are in `L2.GameServer.Skills.Targets`, one per target type the reference implements; `TargetHandlers` is the table and `Skill.GetTargetList` the entry point. The reference reads the target and the ground point from the caster, and the port takes them in a `SkillTargetRequest`. The zone, PvP-flag, duel, Olympiad, alliance and Ctrl-key branches of the reference are not ported: each check is written with the state the port has, and the page lists every gap with the milestone that brings it. Casting is not in M6c: it resolves its targets here and applies effects, so it comes with the first effect wave of M6d. The question of `PARTY_PLEDGE` is answered by the reference, which reads it nowhere, so the port has no code for it; `PARTY_CLAN` is the party-and-clan target. The M6 exit criterion (a party buff on all members) still needs the casting and the buff effects.

*Implementation notes (M6d, first wave):* The casting is `L2.GameServer.Skills.SkillCastFlow`. It starts a cast with the reference's checks, and
lands it on the game tick through `SkillCastTaskManager`, which the game-world bootstrap starts. A cast of a channelled skill, and a skill that
spends an item, are refused with `NotSupportedException` until the channelling loop and the inventory (M9a). The first wave is 19 handlers in
`EffectHandlers`: Buff, Debuff, DefenceTrait, Root, Sleep, Stun, MpConsumePerLevel, DamOverTime, Heal, CpHeal, ManaHeal, ManaHealByLevel, HpByLevel,
MagicalDamage, PhysicalDamage, HpDrain, FatalBlow, Resurrection and DispelBySlot. The plan's list of the wave named "slow" and "Aura Burn", which
are a Debuff and a MagicalDamage in the datapack, so they are in. Three effects of the trainers' skills are not in the wave, because each needs
state that comes later: `GetAgro`, `TargetMe` and `DeleteHate` (Aggression and Peace) need the hate list of the AI, and `ConsumeBody` (Corpse Life
Drain) the decay of a corpse, both M7; `Summon` (Summon Kat the Cat) needs the servitor of M10a. The conditions the wave evaluates are the four the
trainers' skills can be checked with: `player canResurrect`, `player canSummon`, `target race` and `using kind` for a monster. A character's `using
kind` (Power Strike, Mortal Blow, Shield Stun) waits for M9a, because the item templates carry no weapon type. The stub count is 146, and
`DatapackRegistryTests` asserts it. The M6 exit criterion is met in part: a party buff lands on every member in range (`PartyBuffTests`). The
trainers' skills cast in the client are not run, and cannot be run before M7 and M9a.

*Implementation notes (M6d, second wave):* The second wave is 27 handlers in the same table. They are the restores over time and by percentage
(`HealPercent`, `HealOverTime` and the CP and MP forms), the damage variants (`StaticDamage`, `DamOverTimePercent`, `ManaDamOverTime`,
`MagicalDamageMp`, `CpDamPercent`, the two soul damages), the flags and the holds (`Invincible`, `SilentMove`, `Paralyze`, `Petrification`, `Mute`,
`PhysicalMute`, `Fear`, `BlockAbnormalSlot`), the maximum HP and CP and the attack trait, the `Lethal` strike, and the two dispels that need no formula
(`DispelAll`, `DispelBySlotProbability`). `Creature.StartParalyze` and `CreatureStats.AddAttackTrait` are new. Two differences are deliberate and
recorded in `docs/skills-effects-conditions.md`: the soul multiplier is the value for a caster with no soul, because the port has no souls, and the
`CancelReturn` setting is not read, so buffs that a dispel takes off are not given back, as with the shipped `False`. The stub count is 119, asserted
by `DatapackRegistryTests`. The third wave starts with `DispelByCategory` (the cancel-and-steal formula), `EnableCloak`, `ImmobileBuff` and the
trigger effects; the item, servitor, hate and teleport effects wait for M9a, M10a and M7, as the page lists them.

*Implementation notes (M6d, third wave):* The wave is seven handlers: `DispelByCategory` (the cancel of the buff or the debuff slot, through
`Formulas.CalcCancelStealEffects`), `EnableCloak` (a flag on the character), `ImmobileBuff` (a flag that `Creature.MoveToLocation` now refuses a
walk for, together with the death, the stun, the root, the sleep and the paralysis, which the movement did not check before), and the four
`TriggerSkillBy*` effects. The triggers need three things the port did not have, and they are added here: the notices of the attack path
(`Creature.DamageDealt`, `DamageReceived`, `AttackAvoided`, raised by `AttackFlow.Tick`), the notice of a skill that starts (`SkillUsed`,
raised by `SkillCastFlow.Start`), and a lookup of a skill by its id and level (`SkillTable`, which `WorldRegistry` takes and `AddGameWorld`
registers). A trigger's cast is `SkillCastFlow.MakeTriggerCast`, which spends nothing and waits for no cast time. The reference runs the
damage-received listeners on another thread; the port runs them on the tick that lands the hit. `TriggerSkillByDamageReceived` with the `ONE`
target type is refused when it is made, because the port does not track an attacker's target until M7. The stub count is 112, asserted by
`DatapackRegistryTests`. The differences and their reasons are listed in `docs/skills-effects-conditions.md`.

**M7 — Mobs, guards and sandbox spawning.** `Npc → Attackable → Monster` (+ `RaidBoss`, `GrandBoss`) and **`Guard` as an `Attackable` subclass** — the Java `Guard` already extends `Attackable`, so "guards as a mob class" is the existing shape, minus `QuestGuard`. Everything under `Folk` (merchants, village masters, teleporters, doormen, trainers, warehouses, auctioneers, 7-signs priests) is not ported; nor are `Defender`/`FortCommander`/siege guards. AI: `AbstractAI → CreatureAI → AttackableAI` (think-active / think-attack / think-cast, aggro list, hate, clan help, flee), `PlayerAI`, `SummonAI`, the `Intention`/`Action` state enums, the six AI types and the skill-scope bucketing, pumped by an attackable-think task manager on the M3c game-time ticks; chase uses the M3c movement layer. Clan help matters concretely: the trainer's roster is two clans (ORC, RAGNA) with a healer and mages. Aggro and drops on `Attackable`. **Spawning is on demand only:** a `SandboxSpawner` service with `//spawn`-style admin commands and the gRPC `SpawnNpc` path. The roster in `Custom/Sandbox.ini` is an admin-command convenience; `SpawnNpc` accepts any loaded `npc_id` at any coordinates. No `SpawnData`, no spawn groups, no day/night or raid-boss spawn managers. Zones: load the small sandbox set (no Giran peace zones); port `PeaceZone`, `ArenaZone`, `NoPvPZone`, `TownZone`, `DamageZone`, `EffectZone`, `ConditionZone`, `NoRestartZone`, `BossZone` and the cuboid/polygon/cylinder forms. (`FlagPvPZone` and `OlympiadStadiumZone` arrive with their optional milestones.)
*Exit:* an admin spawns a mob at the Giran point and at the Timak coordinates; it aggroes, chases, attacks, uses skills, calls its clan, loses interest and dies with drops; a mob spawned inside an instance stays there.
*Docs:* `ai-and-sandbox`, `zones`.

*Implementation notes (M7):* The zones are in `L2.GameServer.Zones` (the shapes, the ten types, the loader, the index and the membership) and the
monsters' intelligence in `L2.GameServer.AI`, with the monsters in `Actors/`. The zones are the first part, because the peace rule of the aggro reads
them. The datapack's zone files are not all of the trim's kinds: the 21 files hold 1,727 zones, which the loader makes. The reference's `RespawnZone`
points are read and kept, but the respawn does not use them, because the sandbox point is the respawn of every character (PLAN.md, M3d). The
intelligence covers the intentions idle, active and attack, the hate list, the clan's help, the two-minute fight, the return to the spawn, one
offensive skill and the drop roll, and it leaves out the geodata, the archers' retreat, the raid chaos, the suicide and heal skills, the minion
rules and the random walk; `docs/ai-and-sandbox.md` lists them. The four effects that M6d deferred are written. The spawn is on demand
(`SandboxSpawner`), not yet registered in the host, and the admin and bridge callers come with M12 and M8. One defect of the port's own was found on
the way and fixed: an NPC was created with zero HP, so it died at its first blow and never thought (`Npc` now starts with its maximum). The real-client
check is not run. Three behaviours differ from the reference's code and are recorded in the
pages: the thinking is one task for all monsters, the corpse decays within a second of its time, and the drop roll is the datapack's chance without
the level gap, the occurrence limit and the rates.

**M8 — Bridge contract minimum.** `L2.GameServer.Rl` comes alive here, not at the end. Copy `proto/l2env.proto` **verbatim**, generate C# with `Grpc.Tools`, and implement everything that needs nothing beyond M3–M7: `Ping`, `Stats`, `CreateAgent`, `RemoveAgent`, `SpawnNpc`, `DespawnNpc`, `CreateInstance`, `DestroyInstance`, `FormParty`, `Reset` and `Step` over `MoveTo`/`MoveRelative`/`Attack`/`Stop`/`UseSkill` — skills exist since M6, so `UseSkill` is **not** deferred — with `ObservationBuilder` and `EventCollector` for damage and death events. Only `EquipItem` answers "unsupported action" here, counted in `actions_failed` rather than throwing, and the `items`/`weapon_item_id`/`servitor_*` fields of `SelfState` stay at their proto defaults until M9a/M10a; `docs/grpc-training-bridge.md` states that explicitly, so the gap is a documented contract state rather than a surprise for the Python side. The clientless-teleport fix (call the teleport-completion hook when there is no client, or every agent sticks outside the world after the first `Reset`) is in from the first commit. Bind loopback only; bridge failures never block startup.
*Exit:* an own gRPC harness — not `smoke_test`, which needs M9a/M10a — creates an instance at the trainer's default coordinates, creates four agents in it, forms a party, spawns the roster and runs a few hundred `Step` calls with move/attack/skill actions: agents still move and attack after the first `Reset`, `Stats.tracked_npcs` and `agents` stay consistent across episodes, `world_objects` does not grow. The contract-coverage test is green with `EquipItem` declared unsupported.
*Docs:* `grpc-training-bridge` (first half).

*Implementation notes (M8):* The bridge is `L2.GameServer.Rl`, and the contract is `proto/l2env.proto`, copied verbatim from the reference and compiled with `Grpc.Tools`. The service is ASP.NET Core over HTTP/2 without TLS on loopback; a routable address and a taken port disable the bridge and leave the server running. Every call and every action case is either carried out or declared unsupported, and `ContractCoverageTests` checks it against the descriptors; only `EquipItem` is unsupported, until M9a. The agents are characters under the `rl_agents` account; their class skills are taught from the `autoGet` entries of the class trees, which the port now reads (`ClassSkillTrees`). The agents attack through a new intelligence for characters with no client, `PlayerAi`, and its task. Two parts of the port were found broken on the way and are fixed here: no physical hit ever landed in the running server, because nothing called `AttackFlow.Tick` (so the M5 and M7 fights never dealt damage), now done by `HitTaskManager`; and the `WorldRegistry` gains the notices of the whole world (`WorldNotices`), which the event log reads. The M8 exit criterion is run through gRPC by `BridgeEpisodeTests` on the shipped datapack and a fake character store, and passes. Not run: the trainer itself, which needs M9a and M10a. The reference's clientless teleport fix is not needed, because the port's teleport is immediate. The differences and their reasons are in `grpc-training-bridge.md`.

**M9 — Items and equipment.** Two sub-steps, split along the contract line:

- **M9a — Contract minimum.** Templates (`ItemTemplate → Weapon/Armor/EtcItem`), the 17 weapon types / 6 armour types / 39 etc-item types, the 32 body parts mapped to 25 paperdoll slots, `ItemContainer → Inventory → PlayerInventory`, weight and grade penalties, armour set bonuses, the six shot handlers and arrow/bolt consumption. Then the bridge surface: the `EquipItem` action, the `ItemGrant` fields of `CreateAgentRequest` (`equip`, `auto_shot`, `consumable`, including the top-up of consumables on `Reset`) and the `items` / `weapon_item_id` fields of `SelfState`.
- **M9b — Client-demo features.** Warehouse, freight and refund containers, elemental attributes and the option pool, enchanting (scrolls, support items, groups, rates, outcomes, enchant HP bonus), hennas (the High Five "tattoo"/symbol system, 180 entries) with the henna stat func and `character_hennas`, and the remaining item handlers in scope: `EnchantScrolls`, `EnchantAttribute`, `ItemSkills`, `ItemSkillsTemplate`, `SummonItems`, `PetFood`, `ExtractableItems`, `Elixir`, `Book`, `RollingDice`, `Calculator`. Tattoo items 485–496 and 2410 need no special code — they are plain `type="Armor"` chest pieces and arrive with the item data. Warehouse and freight have no NPC in this scope and are reachable through admin commands only; that is recorded in `docs/items-enchant-henna.md`.

*Exit:* M9a — in the client, equip a weapon and armour and fire soulshots and arrows; from the bridge, an agent created with an `ItemGrant` list comes up equipped with auto-shots on, `EquipItem` succeeds, and the `items` list matches the inventory. M9b — enchant an item and apply a henna in the client, with the stat change visible.
*Docs:* `items-enchant-henna`.

*Implementation notes (M9a):* The item layer is `L2.GameServer.Items`: the templates read the datapack's weight, grade, stacking, weapon, armour and other classes, handler, shot counts and stat functions; `ItemContainer` adds, stacks and destroys; `PlayerInventory` puts items on the paperdoll by the rules of the reference (the two-handed weapon and the shield, the full armour and the legs, the rings and the earrings). A worn item's `<stat>` functions are applied to the character with the item as their owner. The weight and the grade penalties are the datapack's passive skills 4270, 6209 and 6213, applied through the effect list, so their values come from the datapack; the armour set skills are the same kind of passive, and a set is complete when each part it names has a worn piece. The six shot handlers are read; the fishing shot is refused, since the port has no fishing. The arrows and the bolts are taken from the inventory by the bow and the crossbow. The character's items are written back on save (`ICharacterStore.SaveItems`); the MySQL statement is not run against a database here. Three differences are recorded in `items-enchant-henna.md`: the item grants add to the starting kit, the attribute bonuses of a set and its enchant skill wait (M9b and the attributes), and the etc item classes number 33 in the reference, not 39. The M9a exit criterion through the bridge is `BridgeItemTests`. Not run: the client's equip and fire, which the exit criterion also names.

*Implementation notes (M9b, in progress):* The enchant functions are `Stats.EnchantFunc` and `EnchantHpFunc`, built by `EnchantFuncs` with the item as
their owner, so they read the item's level when the statistic is calculated and come off with the item: the reference's `FuncEnchant` rates for the
attack, the magic attack, the two defences and the hand, and `FuncEnchantHp` over `stats/enchantHPBonus.xml` with the full armour's 1.5 modifier, which
the item loader attaches to every graded piece of armour. The +4 skill of an item is given while it is worn at level 4 or more and taken away when it comes
off. The data tables are `Data.EnchantItemData` (the 62 scrolls and 20 support items of the trimmed file, an entry whose item is missing or of another
kind skipped as the reference logs it), `Data.EnchantItemGroups` (four item groups and the scroll group 0) and `Data.EnchantHpBonuses`. The process is
`Items.EnchantEngine.TryEnchant`: the scroll's grade, kind, item list and maximum, the blacklist and `DisableOverEnchanting`, the chance of the item
group plus the scroll's and the support item's bonus, and the four outcomes (the level up, a safe failure, a blessed failure to zero, and the destruction
of the item, which is taken off first). The crystals of a destroyed item and the enchant log are not written.
The client's path is in code: `UseItem` (`0x19`, which also puts a wearable item on or takes it off), the item handler table with `EnchantScrolls`,
`RequestExTryToPutEnchantTargetItem`/`RequestExTryToPutEnchantSupportItem` (`0xD0 0x4C`/`0x4D`) with their `0xFE 0x81`/`0xFE 0x82` answers,
`RequestEnchantItem` (`0x5F`), `ChooseInventoryItem` (`0x7C`), `EnchantResult` (`0x87`) and `InventoryUpdate` (`0x21`). The reference's two-second
anti-automation delay is a refusal, since the port has no punishment manager, and its system messages are the port's HTML line. The tests are
`EnchantEngineTests`, `EnchantHpBonusesTests`, `EnchantAttemptTests`, `EnchantScrollsHandlerTests`, the enchant cases of `PlayerItemsTests` and
`ItemTemplatesTests`, and the loopback `EnchantClientTests`.
The hennas are in code: `Data.Hennas` reads the 180 entries with their six attribute deltas, the dye counts and fees and the allowed classes; a character
has the reference's slots (none for a base class, two for a first profession, three after it), `Stats.HennaFunc` reads the worn hennas when an attribute
is calculated with the five-point cap, and the client's packets (`0xC3`, `0xC4`, `0x6F`, `0x70`, `0x71`, `0x72`) are answered with the reference's
`0xEE`, `0xE4`, `0xE6`, `0xE7` and `0xE5`. The window has no symbol maker NPC in the sandbox, so `//henna` opens it. The worn hennas are read and written
with the character in `character_hennas` (`class_index` zero; the reference writes each change at once). The tests are `HennasTests`,
`PlayerHennasTests` and the loopback `HennaClientTests`.
The armour sets are complete now. `Items.ArmorSetRules` reads the pieces of each body part, the shield apart from them, the `skill`, `shield_skill` and
`enchant6skill` lists and the `str`, `dex`, `con`, `int`, `wit` and `men` bonuses; a set is complete when each body part it names has one of its pieces worn,
and the shield is not one of them, as the reference's `containAll` does not read it (the earlier port required it, which is fixed). `Player.RefreshArmorSets`
gives the ordinary skills when the set is complete, the shield skills only while the shield is worn and the enchant skills only while every named part is at
+6 or more, and an enchant level that changes while the item is worn refreshes them (`EnchantEngine`). `Stats.ArmorSetFunc`, added to the character's curves,
adds the set's attribute bonuses when the attribute is calculated, from the set of the worn chest, as the reference's `FuncArmorSet` does. The tests are
`ArmorSetRulesTests`, `ArmorSetBonusTests` and the bridge's `BridgeItemTests`.
The client skill layer is in code. `Player.LearnSkill`/`ForgetSkill` keep a learned skill apart from the temporary ones an item, a set or a penalty gives
(`Actors/PlayerSkills.cs`), and `CharacterLoader` restores the `character_skills` rows and then teaches the `autoGet` skills of the class tree, as the
reference's `restoreSkills` and `rewardSkills` do in that order; `AutoLearnSkills` of `Player.ini` widens the reward to the trainer skills too
(`Skills/SkillLearnSettings.cs`), and `AutoLearnSkillsWithoutItems` is not read because the port does not keep the item a learn may ask for. The learned
skills are written with the character by `ICharacterStore.ListSkills`/`SaveSkills`; `ClassSkillLearning.LearnAutoGetSkills` is the reward and
`LearnClassSkills` the agent's wider path, and both now persist what they teach. The client's list is `SkillList` (`0x5F`, `Clients/SkillServerPackets.cs`):
the passive flag, the level, the id, the disabled byte (always zero, since the port has no clan) and the enchant byte, which is the reference's test of an
enchant level over 99 in the datapack (`SkillRegistry.IsEnchantable`). The enter-world sequence sends it after `HennaInfo`, and learning or losing a skill
during play sends it again: the administrative commands, the class master and the +4 skill of a worn item. The tests are `SkillLearningTests`, the loopback
`SkillClientTests`, the new case of `MySqlCharacterStoreTests`, and the `SkillList` decoder of the integration harness.
The item handlers of M9b are in code too: the conditions of a carried item are checked before it is used or worn (`Items.ItemConditions` over the
evaluator of the skills, extended with the player, target, zone and category checks the item data uses), and an item's skills are applied at once
by `Player.UseItemSkills` through the item handlers `ItemSkills`/`ItemSkillsTemplate`/`Elixir` (an item skill with a stub effect or an untestable
condition is refused before anything changes, and the item is spent by its default action). The extractable items are
`Items.Handlers.ExtractableItems` with the `RateExtractable` rate of `Rates.ini` (now `ItemSettings`), and the two item-granting effects
`Restoration` and `RestorationRandom` are handlers, which brings the effect stubs to 105. The chance of an extractable product is read as a
percentage, which is recorded as a difference from the reference's handler (its own `RestorationRandom` reads percentages), and its
minimum-count loop is cut off when a pass adds nothing, because the reference's loop would not end.
The tests are `ItemConditionsTests`, `ItemSkillsHandlerTests`, `ExtractableItemsHandlerTests`, `ItemEffectTests`, the loopback
`UseItemClientTests`, and the new cases of `SkillConditionTests`. The calculator and the dice are handlers too: `Items.Handlers.Calculator` answers
`ShowCalculator` (`0xE2`) with the item's id, and `Items.Handlers.RollingDice` rolls one to six, shows `Dice` (`0xDA`) to the roller and the
characters that see it, announces the number to the witnesses of a peace zone or to the party, and is guarded by the `RollDice` flood protector. The
die's computed point is used directly, since the port ships no geodata, and the reference's Olympiad refusal has no counterpart (O2). The tests are
`CalculatorHandlerTests`, `RollingDiceHandlerTests` and two new cases of `UseItemClientTests`.
The reuse delay of an item is in code too: `src/L2.GameServer/Actors/PlayerItemReuse.cs` keeps the stamps of the reference's `Creature`, a use of an
item with `reuse_delay` that has not passed is refused with the time left, the items of one `shared_reuse_group` are disabled together, and the client is
told with `ExUseSharedGroupItem` (`0xFE 0x4A`). The stamps are written to `character_item_reuse_save` as wall-clock end times when the character leaves
and restored when it is loaded, the reference's ten-millisecond cutoff included. `equip_reuse_delay`, the pet use and the automatic use are not ported.
The tests are `ItemReuseTests`, the new cases of `CharacterLoaderSaveTests` and `MySqlCharacterStoreTests`, and two more cases of `UseItemClientTests`.
The warehouse, the freight and the refund are in code too: `Items.Warehouse` holds the three containers, whose base location is their own, over the
transfer of `ItemContainer` (a whole item keeps its object id and its enchant level, a stack joins the stack of its id, a count split off takes a new
object id). The private warehouse has the shipped places of the race plus `whLimit`, the freight 200 plus `freightLimit`, and the refund the reference's
twelve items with the oldest dropped. The client's path is `SendWareHouseDepositList`/`SendWareHouseWithDrawList` (`0x3B`/`0x3C`) with the
`WareHouseDepositList`/`WareHouseWithdrawalList` windows (`0x41`/`0x42`), and `//warehouse` opens them, since the sandbox has no warehouse keeper NPC.
`is_tradable` and `is_depositable` are now read from the item data, and the warehouse and the freight are persisted in the item table under their own
`loc` values (`ICharacterStore.ListContainerItems`/`SaveContainerItems`) at enter world and at the save. The freight's package deposit is in code as well:
`//warehouse package` sends `PackageToList` with the account's other characters, `RequestPackageSendableItemList` is answered with `PackageSendableList`
of the carried items whose `is_freightable` is true, and `RequestPackageSend` moves them for the `FreightPrice` of `Player.ini` (1000) per item, checking
the recipient and the freight's places first. A package to an online character goes into its own freight container; one to an offline character writes its
rows at once, since there is no character to write them at its save. The clan warehouse and the refund's merchant are not ported, and are recorded in
`items-enchant-henna.md` and `game-network-protocol.md`. The tests are `WarehouseTests`, the two warehouse cases of `CharacterLoaderSaveTests`, the case of
`MySqlCharacterStoreTests` and the loopback `WarehouseClientTests` and `FreightClientTests`.
The elemental attributes are in code too: `Data.ElementalAttributeData` reads the 30 stones, rough ores, crystals, jewels and energies of
`data/ElementalAttributeData.xml` (copied for M9b; an entry whose item is missing is skipped, as the reference skips it), and an item holds its attributes
on its instance (`ItemInstance.SetElement`, `GetElemental`, `ClearElement`). A weapon's attack element is its template's first attribute, its own first or
none; an armour has one resistance for each element. A worn item's attributes are added as the element's power or resistance at order `0x40`, owned by the
attribute, and come off with the item; the character's attack element is the worn weapon's, as the reference reads it first. The item entry writes the real
attack element, power and six resistances (and `UserInfo` the character's), where it wrote the reference's defaults before. The client's path is
`EnchantAttribute` (`Items/Handlers/EnchantAttribute.cs`, which sends `ExChooseInventoryAttributeItem`), `RequestExEnchantItemAttribute` (`0xD0 0x35`) and
`Items.AttributeEnchant` (a weapon gains 20 then 5, an armour 6 of the opposite element, the level of the stone's kind caps it, an armour holds three
attributes and no opposites, the chance of the stone's kind comes from `Player.ini`), `ExAttributeEnchantResult` (`0xFE 0x61`) and
`RequestExCancelEnchantItem` (`0xD0 0x4E`). The attributes are persisted as `item_elementals` rows read and written with the items; a row of an item
destroyed in play is removed at the character's next save or by the start-up cleanup. The release of an attribute is in code too: `Items.ElementalRelease`
prices it by the crystal grade (S, S80 and S84 separately, for a weapon and an armour), `//releaseattribute` opens the window the reference's
`ReleaseAttribute` bypass opens, `RequestExRemoveItemAttribute` (`0xD0 0x23`) charges the price and takes the attribute off with its function, and
`ExBaseAttributeCancelResult` (`0xFE 0x75`) answers. The reference's price field retains the previous price for a lower grade; the port charges nothing
there. The tests are `ElementalItemsTests`, `ElementalReleaseTests`, `AttributeEnchantTests`, the two elemental cases of
`CharacterLoaderSaveTests`, the case of `MySqlCharacterStoreTests` and the loopback `AttributeEnchantClientTests` and `AttributeReleaseClientTests`.
The enchant options are not started: they name entries of the augmentation option pool, which the trim drops with `augmentation/`, so `EnchantItemOptions.xml`
is not read and `Item.getEnchantOptions` stays at the reference's defaults. The skill enchant (`EnchantSkillGroups`) waits for its own client packets
(`ExEnchantSkillList` and `RequestExEnchantSkill`), which the skill layer does not contain; the pool of the enchant groups is read and the datapack's
`EnchantSkillGroups.xml` is checked, so the data side is ready. The skill enchant is not in the M9b exit criterion, and most of its reference files are GPL (seven of the eleven read for it: `EnchantSkillGroupsData`, `RequestExEnchantSkill` with its route, safe and untrain variants, `RequestExEnchantSkillInfoDetail` and `ExEnchantSkillResult`), so it waits for the licence decision as well. The `Book`, `SummonItems` and `PetFood` handlers wait for the reasons `items-enchant-henna.md` gives.

*Implementation notes (M10a):* The servitor is `L2.GameServer.Actors.Servitor`, a `Summon`: the abstract base, which holds the owner, the intelligence and
the placement beside the owner. Kat the Cat is summoned through its skill's `Summon` effect (`Effects/Handlers/SummonEffects.cs`), which makes it
only when the caster has no summon out. The cast takes the reagent from the inventory when it starts, so the Spirit Ore of the summon is spent, and
a cast without it is refused with `ItemMissing`; the item check that the first wave refused with `NotSupportedException` is done. The servitor's
intelligence is `SummonAi` (follow at 50 to 100 units; the commanded attack through the attack that `PlayerAi` shares), and `SummonTaskManager` runs
the lives, the item intervals and the corpses once per game tick. The store keeps one `character_summons` row per character: it is written when the
character leaves with a live servitor, dropped for an agent when the agent is loaded, and restored when a client enters the world. The plan's
"summon points" is read as the place beside the owner where the servitor appears, since the reference has no such term. The servitor's fields of the
observation are filled, and the mage's summon, its heal and its commanded attack run through gRPC in `BridgeSummonTests`. Three gaps of M8 came up
on the way and are fixed here: the class learning took the `autoGet` skills only, where the reference's `learnClassSkills` takes the trainer's skills
too, so the mage did not know its summon; an agent could not be made of a second profession, which the reference allows and the mage (class 11) is;
and the party's experience share had no servitor penalty. Deferred with their reasons in `docs/pets-and-summons.md`: the pets (M10b), the servitor's
buffs (`character_summon_skills_save`), the regeneration of every creature (closed in M11), the servitor's experience and level, and the packets a client
needs to see a summon. The real-client check is not run. The trainer's `smoke_test` runs unchanged against the server and kills monsters, with Python 3.12 in a
venv outside both repositories (`docs/pets-and-summons.md` has the run). The run found one defect of M7, fixed here: the hate list was read by a
monster's thinking and written by an attack on another thread, and the thinking failed; the list is locked now.

**M10 — Pets and summons.** Two sub-steps:

- **M10a — Servitors (contract).** `Summon → Servitor`, summon points, summon skills, the `servitor_*` fields of `SelfState`, and persistence in `character_summons` / `character_summon_skills_save`. Carry over the two bridge-relevant traps the Java notes record: a stored servitor row blocks every later summon for a clientless character, and a summon's reagent must be topped up or the cast dies inside the condition with nothing reported.
- **M10b — Pets.** `Pet` and `BabyPet`, the 49 pet templates with their per-level stat blocks, control items and `PET_COLLAR`, feeding and hunger, pet inventory and the pet-only equipment slots, pet skills, mount/dismount, and persistence in `pets` / `character_pet_skills_save`.

*Exit:* M10a — a bridge agent summons a servitor across two consecutive `Reset` calls without the stored-row block and the servitor fields appear in the observation; then **`python -m human.smoke_test` runs unchanged and kills a monster**, which only becomes possible here, because that test uses profile skills (M6), grants and shots (M9a) and a summon check (`ref:rl/python/human/smoke_test.py:162`, M10a). From here on the smoke test is a CI regression on every milestone. M10b — summon a pet in the client, feed it, mount and dismount.
*Docs:* `pets-and-summons`.

**M11 — Full bridge contract and trainer parity.** Finish the ten hand-written bridge classes (`RlBridge`, `RlConfig`, `L2EnvService`, `AgentRegistry`, `AgentFactory`, `AgentState`, `EpisodeManager`, `EventCollector`, `ObservationBuilder`, `ActionExecutor` — 2,125 LOC total; the other 81 Java files are generated protobuf) and preserve the documented semantics exactly, including the parts the Python side depends on: `Step` is global and drains events for *all* registered agents; an empty id list in `RemoveAgent`/`Reset` means every agent; `Reset` with `keep_buffs` strips only debuffs; `Reset` does not touch NPCs; damage events may arrive a tick late and are duplicated in PvP; agents are ordinary players. The death penalty, the experience loss on death and the drops on death are out of scope by decision, so no per-character on-event flag switches them off for an agent. Keep this the only project referencing `Grpc.*`.
*Exit:* the trainer-parity test below passes with both its exact-field and its statistical half green. Met: both halves pass against the Java oracle (`tools/parity/`, the implementation notes below).
*Docs:* `grpc-training-bridge` (complete), plus a porting-notes page listing the behaviours `ref:rl/TRAINING.md` §2.8 relies on.

*Implementation notes (M11, in code):* The bridge classes are the ones M8 to M10a built, and the behaviours of `ref:rl/TRAINING.md` §2.8 are checked
against the port in `docs/bridge-porting-notes.md`. Two gaps found there are closed: a skill asked for during a cast is kept and started when the running
cast lands (`SkillCastFlow.Start` and `StartQueued`, commit `cdc30b0`), and the `using kind` condition of a character reads its weapon and armour
(`cc472ab`), which every Power Strike, Mortal Blow and Shield Stun of an agent had been refused by. The regeneration of the reference's `CreatureStatus`
and `PlayerStatus` is applied by `RegenerationTaskManager`: one world task that keeps each creature's due tick, three seconds from the moment a vital
dropped, where the reference starts one task per creature. A character gets HP, MP and CP back, a monster and a summon their HP and MP, and each step is
clamped at the maximum. The status update of a target is written by M3e (`docs/visibility.md`); the status broadcast to the other characters waits for the attack packets (see the gap note after M13). The parity test is run below, with the reference Java server as the oracle on its own
copy of the database and of the deployed tree.
The per-character on-event flag that keeps the death penalty off an agent is not written, because the death penalty, the experience loss and the drops are out of scope by decision and are not
ported; an agent loses nothing, as in the reference, so the flag has nothing to switch off.
The trainer was run against the port with `smoke_test`, then `arena_loop` (15 kills in 3.1 minutes, the counters consistent) and then one
`train_ppo` iteration (the batch filled and `env.close()` left no agents, monsters or objects), all with no Python-side change; new name prefixes
were used, because the restored database copy already holds characters of earlier experiments under the trainer's default prefixes, and a name loads
the existing character with its stored class and items. Those runs found and closed three parity defects: `Creature.ReduceCurrentHp` did not follow the
reference's `reduceHp` (a dead creature now takes no damage and the HP is clamped at zero, where a second blow on a corpse had made the trainer read a
negative HP); a newly created agent whose granted items raise its maximum now starts at full vitals, as the reference hands out the items before it
raises the level; and `SaveState` now writes the maximum HP, MP and CP with the current values, as the reference's `storeCharBase` does, so a
level-raised character no longer keeps a level-1 maximum in its row. A host run with `--run-seconds 45` under a live `arena_loop` also stopped
through the two ordered phases (the bridge, then the clients with their save) in 69 ms, which closes the shutdown-under-load part of M13.

*Implementation notes (M11, parity, passed):* The parity test is `tools/parity/` (`parity_scene.py` and `parity_compare.py`, with the oracle setup in
its README). The oracle is the reference server on its own copy of the database and its own copy of the deployed tree; the reference database
`l2jmobiush5` is never written. The exact scene passes 68 checks: the maximum HP, MP and CP, the level and experience, the weapon, the item list with
the paperdoll slots and enchant levels, the skill list, the effects and their times, the servitor and its maxima, the `Reset` invariants, a move and
an attack after `Reset`, and the `Stats` counters (`world_objects` is not compared: the reference spawns its whole world, the port spawns on demand).
The statistical scene over 100 fights passes: damage per hit Java 206.78 ± 68.67 against C# 202.89 ± 65.39 (1.88 %, inside the 2 % floor), and ticks
to kill 33.10 ± 6.22 against 33.96 ± 6.70 (below twice the standard error of the difference, with overlapping sigma bands; the tick figure carries the
wall-clock attack start, so the 2 % floor is kept for damage and the standard-error rule for ticks). The runs found and fixed four defects:
`Player.LearnSkill` did not apply a class-learned passive (Boost Mana's maximum MP, the weapon masteries); an NPC template's `skillList` was not
applied (`NpcTemplateSkills`; Kat the Cat's `HP Very High` gave 1338 against 2155 maximum HP); a stat function with a condition failed to build
(`EffectFuncs` now keeps the condition and evaluates it when the statistic is calculated, so `<using kind>` follows the weapon in hand); and
`AgentFactory.Create` handed the requested items out after the class skills were taught, where the reference hands them out first. Applying the
passives also corrected the summon bridge tests' wait: a mage with no robe has Spellcraft's half casting speed, so the 15-second summon cast takes
about 28.7 seconds, as in the reference. The status update of a target is written by M3e. The per-character on-event flag is not needed either: the death penalty is out of scope, and
no penalty is ported.

**M12 — Administration through the client.** Two sub-steps:

- **M12a — Registries and the sandbox set.** The 11 handler registries (admin, voiced, user, bypass, chat, item, action click / shift-click, target, punishment, community board), the 10 access levels from `AccessLevels.xml` with their per-level permissions, and command→level binding from `AdminCommands.xml`. Note the reference mismatch to fix rather than copy: 892 registered `admin_*` strings against 469 XML entries, so undeclared commands fall through the lookup. In the C# port the binding is enforced by a **test over `config/AdminCommands.xml` and the registry table** — a build-time failure would need a source generator that reads config, which is not worth it: an implemented command with no XML entry, or an XML entry with no handler, fails that test. Then the ~18 commands the sandbox cannot be driven without: `AdminAdmin`, `AdminHelp`, `AdminHtml`, `AdminSpawn`, `AdminTeleport`, `AdminGoto`, `AdminRecall`, `AdminKill`, `AdminHeal`, `AdminRes`, `AdminInvul`, `AdminLevel`, `AdminCreateItem`, `AdminEnchant`, `AdminTarget`, `AdminGm`, `AdminShutdown`, `AdminReload`.
- **M12b — The rest.** `AdminMenu`, `AdminEditChar`, `AdminEffects`, `AdminSkill`, `AdminDestroyItems`, `AdminExpSp`, `AdminSummon`, `AdminDelete`, `AdminGmChat`, `AdminGmSpeed`, `AdminHide`, `AdminKick`, `AdminDisconnect`, `AdminOnline`, `AdminServerInfo`, `AdminAnnouncements`, `AdminMessages`, `AdminPunishment`, `AdminChangeAccessLevel`, `AdminZone`, `AdminDebug`, `AdminFightCalculator`, `AdminBuffs`, `AdminRide`, `AdminInstance`. Dropped together with the data they need: `AdminShop` (`buylists/`, `multisell/`), `AdminAugment` (`augmentation/`), `AdminTransform` (`transformations/`), plus the siege, territory, manor, Gracia, Hellbound, 7-signs, quest and pathnode ones. Their `html/admin` pages are removed or marked unavailable so the menu has no dead links.

Class change and noblesse via voiced commands backed by `ClassMaster.xml` — the config file only; the Java `ClassMaster` NPC script is not ported and the logic is reimplemented in the voiced handler. Keep `html/admin` (234 files) — the admin UI is HTML-driven.
*Exit:* M12a — a GM account drives a full sandbox session (spawn, kill, heal, item, enchant, teleport, reload) from the client and the command-binding test is green; M12b — every page of the admin menu opens with no unbound command and no dead link.
*Docs:* `administration`.

*Implementation notes (M12a, in code, `af7a22a`):* The two files are read by `Administration/AdminData`, which keeps an immutable snapshot and refuses a command that
no right declares instead of the reference's fall-through grant. `config/AdminCommands.xml` is trimmed to the command names the handler classes serve (52 after M12a, 118 after M12b): the 18 handler classes of
M12a serve, and `AdminCommandBindingTests` fails in both directions when the file and the table drift. The eleven registries are in
`Handlers/HandlerRegistries.cs`; the admin dispatcher and the 18 handlers are in `Administration/`. The client's `SendBypassBuildCmd` (`0x74`),
`RequestBypassToServer` (`0x23`) and `Say2` (`0x49`, for voiced and `//` lines) reach the dispatcher, and the answer is an `NpcHtmlMessage` (`0x19`), because
the system-message packet is not ported. The commands are spawn, kill, heal, res, invul, level, item creation and enchant, move_to, teleportto, goto,
recall, target, gm, shutdown and reload; the differences (no confirmation dialog, no target-selected packet, no respawn, restart stops the process, the
enchant commands bound to the slots their names mean rather than the reference's stale numbers, reload only of the access files, the spawn roster limiting
admin spawns) are listed in `docs/administration.md`. The characters' level, experience, access level and enchant level are now written by `SaveState` and
`SaveItems`, so a change made by a command survives the character leaving the world. The real-client check is not run.

*Implementation notes (M12b, in code):* The character tools are `AdminEditChar` (the information page, the list, the search, the karma, the PK and PVP counts,
the title and the three vitals), `AdminExpSp`, `AdminBuffs`, `AdminSkill` and `AdminDestroyItems`; the server and world tools are `AdminMenu`, `AdminSummon`,
`AdminDelete`, `AdminKick` and `AdminDisconnect`, `AdminGmChat`, `AdminGmSpeed`, `AdminOnline`, `AdminServerInfo`, `AdminChangeAccessLevel`, `AdminZone`,
`AdminInstance`, `AdminAnnounce` and `AdminBan`. `config/AdminCommands.xml` declares 118 commands. `ClassMasterData` reads `config/ClassMaster.xml`, and
`ClassMasterCommands` serves `.classmaster`, `.setclass` and `.noblesse`; the class change replaces the class, the base class and the base values, learns the
new class's skills and survives the character leaving the world. The seven menu pages and the help page are the port's own and link only served commands;
`AdminMenuLinkTests` is the exit check. The commands the reference needs a system the port does not have wait, with their reasons, in
`docs/administration.md`: `AdminEffects` (the visual packets), `AdminDebug` (M13), `AdminFightCalculator`, `AdminMessages` (the system-message packet),
`AdminHide` (the visibility filter), `AdminRide` (the transformations) and the announcements and punishment tables. The real-client check of M12b is not run.

**M13 — Hardening and release.** Flood protectors, secondary auth, shutdown coordinator with ordered persistence (bridge stopped before players are disconnected, while the scheduler and DB are still up), packet-debug logging, GM audit, startup report. Close out opcode coverage from the M3d log of ignored opcodes: every opcode the client actually sent during the sessions above is either implemented or explicitly listed as intentionally ignored — that list, not "everything the client could ever send", bounds this milestone. Appendices: `appendix-a-protocol-notation`, `appendix-b-client-packets`, `appendix-c-server-packets`, `appendix-d-combat-formulas`, `appendix-e-database-schema`, `glossary`. Then `README.md` at the repo root: what this is, requirements, database setup, `dotnet run --project src/L2.Host`, the merged config layout, the sandbox, how to point `rl/python` at it, the licensing/attribution note, and what was deliberately left out.
*Exit:* a clean shutdown under load loses no character state; a long trainer run and a long client session both end without leaks in `Stats`; the ignored-opcode list holds nothing the client needs an answer to.
*Docs:* `hardening`, appendices, `README.md`.

*Implementation notes (M13, in code):* The flood protectors are `Security/FloodProtectorsConfig`, `FloodProtectorAction` and `FloodProtectors`, read from
`FloodProtector.ini` with the reference's defaults and punishments; they are consulted by `CharacterSelect` and `RequestBypassToServer`, the two packets
the port has that the reference protects, and the other thirteen are kept for the packets of the later milestones. The second password is
`SecondaryAuthConfig` over the reference's `config/SecondaryAuth.xml` and its XSD, `SecondaryPasswordAuth` over the `account_gsdata` rows, and the six
extended packets (`0xD0 0x93`–`0x95` in, `0xFE 0xE5`–`0xE7` out); the game half now writes the link's `TempBan` (`0x0A`), which the login half already
read, and the password rows are read before the character list is sent. The packet-debug switches are `PacketDebugSettings` over the five
`Development.ini` keys, with a new network hook for the outbound side. The GM audit is `GMAudit`, called once per accepted command from the dispatcher.
The ordered stop is `ShutdownCoordinator`, registered last so that it runs first: the bridge, then the clients, which saves every character, then the
rest. `StartupReport` logs the totals at the end of the start-up and forces the lazy datapack registries, which adds about three seconds. `IgnoredPacketLog`
exposes its snapshot and the client host reports it at shutdown. The deviations are in `docs/hardening.md`: the jail punishment is a kick, the second
password sends no recovery mail, a failed read of the second password disconnects, and the audit's target is empty. A defect found while writing the
appendices is fixed: `UserInfo` wrote zero in the ten attack and defence fields after the paperdoll, and now writes the calculators' values. No real client session was run, so the
ignored-opcode list of the exit criterion is empty and that check stays open. The five appendices (`appendix-a` to `appendix-e`), `glossary.md` and the
root `README.md` are written. The build is clean, the solution passes 1,542 tests with MariaDB (0 failed, 0 skipped), the host starts and stops through the ordered phases, and
the trainer's `smoke_test` runs unchanged against the build. The new tests are the flood protectors, the second password, the packet-debug switches, the GM
audit and the coordinator.

*Gap found at the end of M13 (owned by M3e, which is started).* The port sends no packet about another object. It has no `CharInfo`, `NpcInfo`, `DeleteObject`, server-side `MoveToLocation` or `StopMove`, no `StatusUpdate` broadcast, no list of the objects a client knows, and no helper that sends a packet to the characters near a point of the region grid. `MoveToLocation` is read from the client only, and the packets the server sends are about the character itself or its own windows. `docs/game-network-protocol.md` says so for the walk, but no milestone schedules the packets that show other objects. Until they exist, the real-client criteria that need another object on the screen cannot pass as written: M5 (a character trades hits with a mob), M7 (an admin-spawned mob aggroes and dies in the client), M9a (firing at a mob) and M12a (spawn and kill from the client). The M11 status broadcast waits for the same packets and for the target packets `Action` and `RequestTargetCanceld`, which are not ported. The visibility layer is a milestone of its own: the objects each client knows, the appearance, movement and removal packets of characters, NPCs and items, sent through the region grid with the instance filter, and checked by byte tests against the reference's packet writers. It is not estimated. M3e is the milestone that owns it, and it is started (the M3e bullet, `docs/visibility.md`). The death penalty is out of scope by decision.

*Update (M3e, second and third slices):* the target packets and the target's status are in code now (`Action`, `RequestTargetCanceld`, `ActionFailed`, `MyTargetSelected`, `TargetSelected`, `TargetUnselected`, `StatusUpdate`), and so are the servitor's `PetInfo` and `SummonInfo`; the gap above is closed for those. The third slice closes the items on the ground too: the death drop, `SpawnItem`, `DropItem`, `GetItem`, the pickup and the removal by time are in code (`docs/visibility.md#items-on-the-ground`). The fourth slice closes the attack packets: `Attack`, `AutoAttackStart` and `AutoAttackStop` are in code, sent through the same visibility exchange (`docs/visibility.md#a-swing`), so the real-client criteria of M5, M7 and M9a now have every packet they name. Still open: the real-client check itself, the second hit of a dual, fist or pole attack, the reference's stance task and the skill packets. The walks and the stops of a character are sent to the character too.

## Sizing, risk and stop criteria

The sandbox trim buys scope clarity, not volume: 20,892 items, 8,136 skills, 165 effect handlers, 34 target handlers, 88 conditions, the AI tree, party, instances and the full client protocol are still the bulk of the server. Before M0 starts, each milestone gets a size estimate in `docs/overview.md` (in working days, with M4a and M6d carrying the widest bands); that table is re-estimated at every milestone boundary and the actuals are kept next to the estimates.

Named risks, each with its fallback:

- **`DocumentBase` func/condition semantics (M4a).** ~90 string cases with subtle Java behaviour. Fallback: narrow the first pass to the names the trimmed data actually uses — the loader test reports that list — and stub the rest.
- **Combat parity (M5, M11).** Formula drift is invisible until the numbers are compared. Fallback: keep the Java oracle running and compare per scene rather than per build; accept the stated tolerance instead of exactness.
- **Effect handler long tail (M6d).** Fallback: wave order by reference count; a training run can start after the first two waves as long as the stub counter covers only skills nothing in scope casts.
- **Timing and determinism (M11).** `Step` is wall-clock driven, so exact reproduction of a Java run is not achievable. Fallback: the tolerance-based parity definition below.

**Stop criteria.** If M11 parity cannot be reached, the acceptable degradations, in this order: (1) damage within tolerance but not matching the mean, (2) different tick counts with the same episode outcome, (3) a retrained policy instead of a transferred one. Losing agent/NPC bookkeeping consistency (`Stats` leaks), losing `Reset` correctness, or needing Python-side changes are **not** acceptable degradations — any of those three means the port missed its stated goal, and the plan is reopened rather than patched.

## Optional, after parity

Neither of these is needed by the trainer or by the sandbox goal; both are large. They start only once M11 is green.

**O1 — PvP, PK and duel.** PvP flag with its timer task, karma set/decay/threshold and the chaotic transition, kill handling, `karmaLoss.xml`, duel manager and its packets, `FlagPvPZone`, anti-feed and dual-box checks, and the PvP custom configs (announce, reward item, title colour). Brings in `PVP.ini`. The `CreateInstance(pvp=true)` semantics defined at M3b are extended here, not changed.
*Docs:* `pvp-and-pk`.

**O2 — Olympiad.** The period/cycle scheduler, registration queues, game-task slots and state machine, the normal / classed / non-classed / teams game modes, `OlympiadStadiumZone` and the four arena instance templates (on the M3b instance world), spectating, the hero system and its diary, and `olympiad_*` / `heroes*` persistence. Registration and status go through voiced commands and `//olympiad` admin commands instead of the arena NPC. Brings in `Olympiad.ini`, `instances/Olympiad/`, `ref:html/olympiad`.
*Docs:* `olympiad`.

## Critical reference files

Every path below is in the reference repository.

| What | Where |
|---|---|
| Porting order, pitfalls, milestones | `ref:docs/35-reimplementation-checklist.md` |
| Boot order and why | `ref:docs/09-game-server-bootstrap.md` |
| Crypto and wire format | `ref:docs/03-cryptography.md`, `ref:docs/02-networking-engine.md` |
| World model, movement, instances | `ref:docs/10-game-world-model.md`, `ref:docs/21-instanced-dungeons.md`, `ref:java/.../gameserver/entity/actor/Creature.java`, `ref:java/.../gameserver/entity/instancezone/InstanceWorld.java` |
| Game time, movement ticks, AI timeouts | `ref:java/.../gameserver/taskmanagers/GameTimeTaskManager.java`, `ref:java/.../ai/AbstractAI.java`, `ref:java/.../ai/AttackableAI.java` |
| Party and groups | `ref:docs/28-groups-and-social.md`, `ref:java/.../gameserver/entity/groups/Party.java` |
| Opcode tables | `ref:docs/appendix-b-client-packets.md`, `ref:docs/appendix-c-server-packets.md`, `ref:java/.../network/{ClientPackets,ExClientPackets,ServerPackets}.java` |
| Combat formulas | `ref:docs/appendix-d-combat-formulas.md`, `ref:docs/17-combat-and-formulas.md`, `ref:java/.../mechanics/stats/Formulas.java` |
| XML dialect (the hard part) | `ref:java/.../util/{DocumentBase,DocumentSkill,DocumentItem}.java`, `ref:dist/game/data/xsd/` |
| Zones, including the Giran peace polygons | `ref:dist/game/data/zones/{peace,custom_town}.xml`, `ref:java/.../entity/zone/type/{PeaceZone,TownZone}.java` |
| Schema | `ref:docs/appendix-e-database-schema.md`, `ref:dist/db_installer/sql/{login,game}/` |
| Bridge contract and its traps | `ref:rl/proto/l2env.proto`, `ref:rl/TRAINING.md` §2.8, `ref:java/.../gameserver/rl/*.java`, `ref:rl/python/shared/l2env/client.py` |
| Trainer coordinates, roles, mob roster | `ref:rl/python/human/smoke_test.py`, `ref:rl/python/human/party_profile.py`, `ref:rl/python/human/arena_loop.py` |
| Role → class map for the docs | `ref:CLAUDE.md` |

## Verification

- **Unit tests.** Blowfish against known vectors at all three key lengths; the XOR checksum and XOR-pass round-trips; the game cipher round-trip including feedback; SHA-1+Base64 against a row from the `accounts` table; packet parse/serialize round-trips for the enter-world set; `Formulas` cases against the constants table in `appendix-d`; INI reader including section overrides and `GetIntArray`; movement arrival and position integration; game-time tick arithmetic.
- **Loader tests.** Load the trimmed datapack and assert the counts (items, skills, NPC templates, hennas, pets, armour sets); assert the trainer's roster ids resolve; assert every `<effect name>` and condition name in the data resolves in the compile-time table, and report the stub count; assert the sandbox start point is inside no loaded `PeaceZone`.
- **Contract coverage test.** One test walks the 11 RPCs of `proto/l2env.proto` **and the 7 `AgentAction` cases** and asserts each is implemented or explicitly declared unsupported with a reason — the guard against the contract drifting away from `ref:rl/python/`.
- **Admin binding test.** Every implemented `admin_*` command has an `AdminCommands.xml` entry and every entry has a handler.
- **Integration.** `dotnet run --project src/L2.Host` starts both listeners and the loopback link in one command; a test harness walks login → server list → `PlayOk` → game connect → character select → enter world against a test schema; CI provisions MySQL and applies `sql/` for it.
- **Real client.** Connect a High Five client (protocol 267/268/271/273): create a character, confirm it spawns at 82512/148649/−3495, spawn a mob with an admin command, fight it, take and deal damage, equip and enchant an item, apply a henna, use soulshots and arrows, summon a servitor and a pet, and exercise the admin menu. Log every ignored opcode for M13. The spawn, fight and admin-menu steps need the visibility layer first (M3e, started).
- **Trainer parity — the decisive test.** Point the existing Python stack at the C# server unchanged, with **no Python-side arguments or files changed** — that is what "unchanged" means, and in particular the default Timak coordinates and the Python-side mob roster are used as they are: `python -m human.smoke_test`, then `python -m human.arena_loop`, then a short `python -m human.train_ppo` run. Parity is defined in two halves, because the world is not deterministic:
  - **Exact,** per agent and per scene: `max_hp`/`max_mp`/`max_cp`, the derived stats (p_atk, m_atk, p_def, m_def, speeds), known skill ids with their reuse values, buff and debuff durations, item ids with their paperdoll slots and enchant levels, presence of `servitor_object_id`, the bookkeeping in `Stats` (`tracked_npcs` equals the spawned count, `agents` equals the party size, `world_objects` does not grow, `algo.stop()` leaves zero agents), and the behavioural invariants (agents still move and attack after the first `Reset`; `Reset` does not touch NPCs; `keep_buffs` strips only debuffs; an empty id list means all agents).
  - **Statistical,** over N ≥ 20 runs of the same scene on both servers: per-hit damage and ticks-to-kill compared as mean ± σ against a stated tolerance (start at 2 % on the mean with overlapping σ bands, recorded in `docs/grpc-training-bridge.md`). Hit/miss, crit and AI think jitter make a byte-for-byte observation diff impossible; `--seed` in the Python tests seeds Python only, so a `Development.ini` key seeds the server RNG for these comparisons, and the seeded runs are compared field by field wherever the spec makes that well-defined.
- **Side-by-side.** The Java server is the oracle for any behavioural question (a damage number, a buff duration, a packet byte) by running both and comparing. Each server has its own schema — Java keeps `l2jmobiush5`, C# uses its restored copy. Never point both at one database: each runs its own `IdManager`/`IdAllocator` with a startup cleanup pass over the same `characters` and `items` tables, so a shared database means colliding object ids and overwritten rows.
