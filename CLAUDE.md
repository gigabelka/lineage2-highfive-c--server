# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository. All answers must be in Russian.

## Project state

A C# (.NET 10) port of the L2J Mobius CT 2.6 High Five server, built to run the reference Python trainer unchanged. `PLAN.md` is the plan; `docs/overview.md` is the status. Milestone M0 (foundation) is implemented on branch `m0-foundation`. Milestone M1 (crypto and network framework) is implemented on branch `m1-crypto-network`, which starts from `m0-foundation`; its one open exit check needs a running database. Milestone M2 (login server and inter-server link) is implemented on branch `m2-login-link`, which starts from `m1-crypto-network`; the real-client check is not run. Milestone M3 (game bootstrap, world, instances, game time, movement) is implemented in parts on branch `m3-game-world`, which starts from `m2-login-link`: M3a to M3c are done; M3d is in code: the client listener, the protocol check, the play request, the dispatch table (see `docs/game-network-protocol.md`), the kick, `RequestRestart`, and its character list, creation, enter world and death on the trimmed datapack in `data/`. Its real-client check is not run. M4a and M4b are in code. The XML reader and its schema check (`src/L2.Commons/Xml/`) are committed in `fecfa24`; the shared dialect, the skill and item documents (`src/L2.GameServer/Documents/`) and the registries (`src/L2.GameServer/Data/`) are committed in `533c42f`. M4's exit criterion is tested by `DatapackRegistryTests`, and its counts are in `docs/data-layer.md`. M5 (stats and combat) is committed on `m3-game-world` (`70d74bd`); its page is `docs/combat-and-formulas.md`. M6a (the skill model, the effect catalogue and the effect list) is committed on `m3-game-world` (`f42eecd`); its page is `docs/skills-effects-conditions.md`. M6b (the party: `Groups/`, its loot and experience rules, the `PARTY` affect scope) is committed on `m3-game-world` (`4da68af`); its page is `docs/party.md`. M6c (the 34 target handlers in `Skills/Targets/` and `Skill.GetTargetList`) is committed on `m3-game-world` (`6508301`); its page is `docs/skills-effects-conditions.md`. M6d's first wave (the casting in `Skills/SkillCastFlow.cs`, the four conditions in `Skills/SkillConditions.cs`, and 19 effect handlers in `Effects/Handlers/` with the table `Effects/EffectHandlers.cs`) is committed on `m3-game-world` (`b52fd44`). Its second wave (27 more handlers in the same table and files: the restores, the damage variants, the flags, the maximum HP and CP, the attack trait, the lethal strike and two dispels) is committed on `m3-game-world` (`5345259`). Its third wave (7 more: `DispelByCategory` with `Formulas.CalcCancelStealEffects`, `EnableCloak`, `ImmobileBuff`, and the four triggers in `Effects/Handlers/TriggerEffects.cs`, fed by the notices of `Creature` raised on the attack path and by `SkillCastFlow`, and the `SkillTable` of `WorldRegistry`) is committed (`c38d533`). M7 (the zones in `Zones/`, the monsters' intelligence in `AI/` with the monster classes in `Actors/`, the on-demand spawn in `Sandbox/SandboxSpawner.cs`, and the four aggro and corpse effects in `Effects/Handlers/AggroEffects.cs`) is committed on `m3-game-world` (`40fd526` for the zones, `cdaaf9b` for the rest); its pages are `docs/zones.md` and `docs/ai-and-sandbox.md`. The other 107 effect handlers are stubs; the ones left wait for M9b and M10b, for the trap effects and for the hate effects that are not written yet. M8 (the gRPC bridge, `L2.GameServer.Rl`, with `proto/l2env.proto`) is committed on `m3-game-world` (`cdaaf9b`); its page is `docs/grpc-training-bridge.md`. M9a (the items: the templates, the inventory and the paperdoll, the weight and grade penalties, the armour sets, the shots and the arrows, and the bridge's grants, equip and items; its page is `docs/items-enchant-henna.md`) is committed on `m3-game-world` (`cdaaf9b`). M10a (the servitors: the `Summon` effect in `Effects/Handlers/SummonEffects.cs`, `Actors/Servitor.cs`, `AI/SummonAi.cs`, `Summons/SummonTaskManager.cs`, the `character_summons` row, the servitor fields of the bridge, the reagent top-up; its page is `docs/pets-and-summons.md`) is committed on `m3-game-world` (`a45bf88`); the trainer's `smoke_test` runs unchanged against the server and kills monsters, and its real-client check is not run. M9b and M10b are deferred by decision, and M11 onward are not started. Several reference files behind the zones and `DeleteHate` are GPL, not MIT: the licence decision is open in PLAN.md (*Licensing*).

The reference tree is `c:\MyProjecs\l2J-Mobius-CT-2.6-HighFive\`. Paths written `ref:...` in `PLAN.md` point there.

## Commands

```
dotnet build L2.sln -warnaserror
dotnet test L2.sln                                   # 12 database tests skip without L2_TEST_MYSQL
L2_TEST_MYSQL="Server=127.0.0.1;Port=3306;User ID=root;Password=" dotnet test L2.sln
dotnet run --project src/L2.Host -- --role both --run-seconds 10
dotnet run --project src/L2.Tools.DbInstaller -- install --database l2jmobiush5_cs --mode existing
dotnet run --project src/L2.Tools.DbInstaller -- check-kamael --database l2jmobiush5_cs
```

Local MySQL is XAMPP MariaDB 10.4 (`C:\xampp\mysql\bin\mysqld.exe`, root without password, port 3306).

## Things to know

- **Never write to the reference database `l2jmobiush5`.** The C# server uses its copy `l2jmobiush5_cs`; the installer refuses the reference name. Read the reference only with dumps or read-only queries. See `docs/database.md`.
- The reference database lacks 7 indexes that `sql/game` declares. `existing` mode reports them and does not create them.
- Configuration is one merged tree, `config/`. `Threads.ini` and `Network.ini` have `[Login]` and `[Game]` sections for the values that differ between the halves; `docs/configuration.md` maps every key.
- The port is derived from L2J Mobius (MIT). When a file follows a specific Java class, keep its "Ported from" header and the entry in `NOTICE` current.
- Warnings are errors. Suppressions are listed with reasons in `Directory.Build.props` and `docs/solution-layout.md`.
- Scripts that change data, such as `sql/maintenance/kamael-remove-characters.sql`, are run only on the C# copy and only with the user's confirmation.
- `.gitattributes` sets `* text=auto`: the repo stores LF, the working tree may hold CRLF. Git's CRLF warnings on this machine are expected.
- The GitHub remote is `lineage2-highfive-c--server` and the local folder is `lineage2-highfive-c#-server`. Quote the path in shell commands because of the `#`.
- Commits are local until the user asks for a push.
