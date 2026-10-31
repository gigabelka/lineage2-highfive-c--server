# Lineage II High Five server in C#

A port of the L2J Mobius CT 2.6 High Five server to .NET 10, built to run the Python
reinforcement-learning trainer in `rl/` unchanged. The scope is a sandbox: one town square,
combat, equipment, enchanting, hennas, pets, shots and the training bridge. Quests, service NPCs,
clans, sieges and Kamael are out of scope.

**Status: milestone M0 (foundation) in progress.** The server does not yet accept connections.
The plan is in [PLAN.md](PLAN.md); the documentation for each milestone lands in [docs/](docs/).

## Requirements

- .NET SDK 10 (the SDK is pinned in `global.json`)
- MySQL 8 or MariaDB 10.4+ with `utf8mb4`

## Build and test

```
dotnet build L2.sln
dotnet test L2.sln
```

Database-backed tests run only when `L2_TEST_MYSQL` holds a connection string without a
database name, for example `Server=127.0.0.1;Port=3306;User ID=root;Password=`. They create and
drop their own throwaway schemas.

## Licence

MIT. This project contains code ported from L2J Mobius, which is also MIT; its notice is in
[NOTICE](NOTICE). The game data is not covered by that licence and is not redistributed here.
