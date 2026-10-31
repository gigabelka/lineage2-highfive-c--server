# Bootstrap

The host starts the two halves in one fixed order, and the order is the dependency graph. This page lists the order as the code has
it after milestone M3c, and maps each step to the reference's sections of `ref:docs/09-game-server-bootstrap.md`. The reference has
seventeen sections; the port has the ones whose content is in scope (see [PLAN.md](../PLAN.md)).

## The order in the host

Each step is a hosted service, and the host starts them in registration order (`src/L2.Host/Program.cs`):

| # | Step | Reference section | Status |
|---|---|---|---|
| 1 | Configuration is read and validated, before any service exists | before the first section | done |
| 2 | `ServerBootstrap`: the database answers, the pool opens when `TestDatabaseConnections` is on | 1 Database | done |
| 3 | `ServerBootstrap`: object ids are allocated; the start-up cleanup runs first (game role) | 3 IdManager | done |
| 4 | Login half: the listener on the client port (login role) | 17 (the login side of the link) | done in M2 |
| 5 | `GameWorldBootstrap`: the in-game clock and the movement task start; the grid and the reserved instances are reported | 2 ThreadPool (clock), 5 World | done in M3 |
| 6 | `GameLinkHost`: the link to the login half, with retries | after boot, the link | done in M2 |
| 7 | `GameClientHost`: the client listener on `GameserverHostname:GameserverPort` (game role) | 12 network last (`GameServer.java`) | done in M3d, the handshake part |

The reference starts the game client listener last, after the world is loaded, and so does the port. The listener is registered last
(`AddGameClients`), so it binds only when the world and the link have started. The protocol behind it is in
[game-network-protocol.md](game-network-protocol.md).

## What the world step does

The world step does three things, in this order:

1. starts `GameTimeTaskManager`, which reads the clock once and then runs every 100 ms, so that the first movement sees a valid tick;
2. starts `MovementTaskManager`, which runs every 100 ms;
3. logs the grid dimensions, the reserved instances and the in-game time.

The grid and the registry are created when the host builds the services, because their constructors are cheap. The regions are created on
first use (see [world-model.md](world-model.md)).

Shutdown runs the services' stop methods in reverse order: the link first, then the world step (the movement task, then the clock), then the
login half, then the bootstrap. The host log of a `--role both` run shows the link and the login half stopping in that order.

## Reference sections that are not in scope yet

The reference's sections 4 (scripting), 6 (data), 7 (skills), 8 (items), 9 (characters), 10 (clans), 11 (geodata), 12 (NPCs) and the later ones
load data or start managers that do not exist in the port. Each arrives with its milestone. The geodata section is worth a note: the port has
no geodata engine, and movement is permissive by construction (see [movement.md](movement.md)).

## Failure behaviour

A failure in step 2 or 3 stops the host with exit code 1: a server that cannot read its database must not accept connections. A failure in the
world step is not caught there; the .NET host does not start the services after a failing one, so the host stops as well. The link is
different: the game half keeps retrying when the login half is down, and the host starts without waiting for it.

The client listener catches its own failures: a bind error, or `PacketEncryption = True`, logs a critical error, sets exit code 1 and stops the
host. A failure of the database check does not stop the listener from starting, because the database check only requests the stop; the
listener may bind for a moment before the host shuts down.
