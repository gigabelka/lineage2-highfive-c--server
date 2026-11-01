# Lineage II High Five server in C#

A port of the L2J Mobius CT 2.6 High Five server from Java to .NET 10, built to run the reference Python reinforcement-learning trainer
unchanged. The world is a sandbox: the Giran town square and the trainer's Timak Outpost point, combat, skills, equipment, servitors, zones and
the gRPC training bridge. There is no open world, no quests, no service NPCs, no clans, no sieges and no Kamael.

The plan, its milestones and their exit criteria are in [PLAN.md](PLAN.md). The status and the size estimates are in
[docs/overview.md](docs/overview.md); the milestone pages are in [docs/](docs/).

**Status.** M0 to M12b are in code, and M13 (hardening) is in code on branch `m3-game-world`: the flood protectors, the second password, the debug
switches, the GM audit, the ordered shutdown and the start-up report. The **real-client checks have not been run**, because there is no Lineage II
client on this machine; the trainer's `smoke_test` runs unchanged against the server and kills monsters. The M11 parity test waits for the Java
oracle, M9b is in progress (the item enchant and the hennas are in code, the warehouse, freight, refund and elemental attributes are not), and M10b (pets)
is deferred by decision. Every deviation is recorded in the page of its milestone.

## Requirements

- .NET SDK 10 (pinned in `global.json`)
- MySQL 8 or MariaDB 10.4+, with `utf8mb4`
- For the trainer: Python 3.12 with the reference's `rl/python/requirements.txt`

## Database

The server runs against a **copy** of the reference database. The reference's `l2jmobiush5` stays the oracle and is never written to.

```
# From the reference's dump, or from sql/ for a fresh schema:
dotnet run --project src/L2.Tools.DbInstaller -- install --database l2jmobiush5_cs --mode existing
dotnet run --project src/L2.Tools.DbInstaller -- check-kamael --database l2jmobiush5_cs
```

The default connection is `localhost:3306`, user `root`, no password, database `l2jmobiush5_cs`, in `config/Database.ini`. The installer refuses
the reference name, reports the seven indexes the reference schema lacks in `existing` mode, and refuses a schema that still holds Kamael class
ids. See [docs/database.md](docs/database.md).

The 23 database tests run only when `L2_TEST_MYSQL` holds a connection string without a database name:

```
L2_TEST_MYSQL="Server=127.0.0.1;Port=3306;User ID=root;Password=" dotnet test L2.sln
```

## Build, test and run

```
dotnet build L2.sln -warnaserror
dotnet test L2.sln
dotnet run --project src/L2.Host -- --role both
```

`--role` is `login`, `game` or `both` (the default). `--config-dir DIR` points at the configuration tree, and `--run-seconds N` stops the host
after a fixed time. The process starts the database check, the object ids, the world, the login half, the link, the game listener and the bridge,
writes a start-up report, and stops in an ordered sequence: the bridge, the clients (which saves every character), then the rest. See
[docs/bootstrap.md](docs/bootstrap.md) and [docs/hardening.md](docs/hardening.md#ordered-stop).

## Configuration

One merged tree, `config/`, replaces the reference's separate login and game trees. The key files:

| File | Contents |
|---|---|
| `Shared.ini` | Link port, datapack root and logging |
| `LoginServer.ini`, `GameServer.ini` | The halves of the reference's `Server.ini` |
| `Database.ini` | The connection and the pool |
| `Threads.ini`, `Network.ini` | Shared values with `[Login]` and `[Game]` sections |
| `General.ini`, `Player.ini`, `NPC.ini`, `Rates.ini`, … | Copied from the reference |
| `FloodProtector.ini`, `SecondaryAuth.xml`, `Development.ini` | The hardening switches (M13) |
| `AccessLevels.xml`, `AdminCommands.xml`, `ClassMaster.xml` | The administration |
| `Custom/Sandbox.ini` | Start and respawn point, radius, the admin spawn roster |
| `Custom/RlBridge.ini` | The bridge: on by default, loopback `127.0.0.1:50051` |

Every key, its default and the differences from the reference are in [docs/configuration.md](docs/configuration.md).

## The sandbox

- The start and respawn point is `82512 / 148649 / -3495` (Giran central square), from `Custom/Sandbox.ini`. No loaded peace zone contains it.
- The trainer uses `72300 / 81100 / -3474` (Timak Outpost) and a fixed roster; the world, movement and AI work there as well.
- Mobs exist only on demand: an admin command (`//spawn_monster` with the roster of `Custom/Sandbox.ini`) or the bridge's `SpawnNpc`, which
  accepts any loaded NPC id at any coordinates. `spawns/` is not ported.
- Dynamic instances (the bridge's `CreateInstance`) isolate their objects from the shared world.
- The geodata ships empty, so line of sight is permissive and the movement exit criterion is stated for open ground only.

## Pointing the trainer at it

1. Start the server with the bridge on: `dotnet run --project src/L2.Host -- --role both`. It logs
   `RlBridge: listening on 127.0.0.1:50051` and the start-up report.
2. Run the reference's Python from its own tree with a Python 3.12 environment that has `rl/python/requirements.txt` installed (on this machine:
   `C:\Users\viktor\.venvs\l2-rl`, created with `uv`, outside both repositories):

   ```
   cd C:\MyProjecs\l2J-Mobius-CT-2.6-HighFive\rl\python
   C:\Users\viktor\.venvs\l2-rl\Scripts\python.exe -m human.smoke_test
   C:\Users\viktor\.venvs\l2-rl\Scripts\python.exe -m human.arena_loop
   C:\Users\viktor\.venvs\l2-rl\Scripts\python.exe -m human.train_ppo --checkpoint-dir <scratch>
   ```

   No Python file or argument is changed: that is what "unchanged" means. The bridge's address and the observation settings come from the same
   `Custom/RlBridge.ini` keys the Python side reads.

`train_ppo` writes to a scratch `--checkpoint-dir`; `arena_loop` never ends on its own, and after a hard stop its agents can remain on the bridge
(restart the server before the next run). The trainer's conventions are listed in [docs/bridge-porting-notes.md](docs/bridge-porting-notes.md) and
[docs/grpc-training-bridge.md](docs/grpc-training-bridge.md).

## What is deliberately left out

Quests, `spawns/`, service NPCs (merchants, teleporters, village masters, warehouses), villagers, clans, sieges, castles, forts, the manor, the
seven signs, the Olympiad, PvP/karma/duel (optional O1), Kamael, geodata, the M9b warehouse, freight and refund, pets (M10b), the client-side party,
trade and shop packets, and the game cipher. Each is recorded with its milestone or its decision in [PLAN.md](PLAN.md) and the page of its area.

## Licence and attribution

MIT. The port derives from L2J Mobius CT 2.6, which is MIT; its notice, the Bouncy Castle notice and the list of GPL reference files that the port
follows are in [NOTICE](NOTICE). Several of those files — the zone classes, `DeleteHate`, some administration commands, the servitor, the Summon
effect, `proto/l2env.proto` and the second password — carry the reference's GNU GPL header, and their licence decision is open in
[PLAN.md](PLAN.md#licensing). The datapack content, the protocol and the game data derive from NCSoft's Lineage II and are not covered by the MIT
licence; the repository stays private and ships no client files.
