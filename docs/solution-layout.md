# Solution layout

## Projects

```
L2.sln
src/
  L2.Commons/            configuration, scheduler, database access, object ids, Rnd, Blowfish and the checksums, and the datapack XML reader with its schema check (Xml/)
  L2.Network/            transport (listener, client, frames, packet executor) and the login and game ciphers
  L2.LoginServer/        login half: client connection, login checks, server list, play request, the login side of the link
  L2.GameServer/         game half: the world (World/, Actors/, Instances/, Movement/, Time/), the link to the login half (Link/), the client side (Clients/), the characters, their table and their creation (Characters/), the sandbox point (Sandbox/), the datapack reader (Documents/: the shared dialect, the skill and item documents, the effect and condition name registries) and the tables and registries the game half reads (Data/, see data-layer.md) and the bootstrap section (Bootstrap/), the statistics and the combat formulas (Stats/, Combat/, see combat-and-formulas.md), the skills, their casting, their conditions, their target handlers and the effect list (Skills/, Skills/Targets/, Effects/, Effects/Handlers/, see skills-effects-conditions.md), the parties and their rewards (Groups/, see party.md), the summons of the characters (Actors/Summon.cs and Servitor.cs, AI/SummonAi.cs, Summons/SummonTaskManager.cs, see pets-and-summons.md), the eleven handler registries (Handlers/) and the administration (Administration/, see administration.md); nullable is disabled project-wide and enabled file by file (see below)
  L2.GameServer.Rl/      the gRPC training bridge (M8): the service on loopback, the agents, the episodes, the observations and the event log; the only project that references Grpc.* (see grpc-training-bridge.md). Its contract is proto/l2env.proto, compiled at build time
  L2.Host/               single entry point: --role login|game|both
  L2.Tools.DbInstaller/  schema installer and maintenance checks
tests/
  L2.Commons.Tests/      unit tests for L2.Commons, including the crypto primitives against reference vectors
  L2.Network.Tests/      ciphers against reference vectors; the link framing; loopback tests of the transport on real sockets
  L2.LoginServer.Tests/  login checks, registry, subnets, bans and the server name table, with in-memory stores
  L2.GameServer.Tests/   the game half's hex id file and address table
  L2.GameServer.Rl.Tests/  the bridge contract: every call and every action of proto/l2env.proto is carried out or declared unsupported, and the configuration keys
  L2.Integration.Tests/  installer, start-up cleanup, SQL tests, the login SQL, and the login end to end on loopback sockets;
                         database tests need L2_TEST_MYSQL
config/                  merged configuration tree (see configuration.md)
sql/                     schema copied from the reference (login/, game/) and maintenance/
docs/                    English documentation
```

`L2.Network` references `L2.Commons` and nothing else in the solution. `L2.LoginServer` and `L2.GameServer` reference `L2.Commons`
and `L2.Network`. The host references the three of them, and `L2.GameServer` does not reference `L2.LoginServer`: the two halves
meet only on the link, over TCP.

## Target framework and packages

- `net10.0` and C# 14 (`LangVersion latest`). The plan said .NET 10; the machine has the .NET 10 SDK only,
  and the decision to move was made with the user.
- `global.json` pins SDK `10.0.402` with `rollForward: latestFeature`.
- Central package management in `Directory.Packages.props`. Every version is listed there once.
- FluentAssertions is pinned to 7.x. Version 8 moved to a commercial licence (Xceed), and this
  repository is MIT.
- `Microsoft.Extensions.Logging` is the logging surface; Serilog is the sink, configured in
  `L2.Host`.

## Analyzer posture

`Directory.Build.props` sets `TreatWarningsAsErrors`, `AnalysisMode=Recommended` and `Nullable`.
Suppressions are listed in `NoWarn`, each with its reason next to it:

| Code | Scope | Reason |
|---|---|---|
| `CA1848`, `CA1873` | all projects | Prefer `LoggerMessage` delegates and avoid evaluating log arguments when disabled. Both are hot-path rules. The game-time tick logs only when the night changes, and the movement only when an update fails. Revisited in M3c and kept; revisit when packets are logged per request (M3d). |
| `CA1707` | test projects | xUnit names read `Method_does_something_when_x` by convention. |

The list is reviewed at every milestone and should shrink. `NoWarn` is set in one line on purpose: MSBuild
does not reliably strip line breaks inside a property value.

Suppressions that are not global sit next to the code they cover, as a `SuppressMessage` attribute with a justification:

| Code | Where | Reason |
|---|---|---|
| `CA5350` | `PasswordHasher.Hash` | SHA-1 is the stored format of `accounts.password`, fixed by the existing rows and the reference server. |

The M1 code has no other suppression. `CA1001` (a type that owns disposable fields must be disposable) fired on the first
build of the transport; it was fixed in the code, not suppressed: a client owns no cancellation source, and its queues are
completed when it disconnects.

## Nullability

Nullable reference types are on in every project except `L2.GameServer`. The Java sources are full of
null-tolerant code, and strict nullability across a port produces annotation churn that hides real
mistakes. `L2.GameServer` turns it on file by file with `#nullable enable` as each area is ported.

## Patterns

- Infrastructure (configuration, database, scheduler, logging) goes through the DI container.
- Data registries and world managers are interfaces, registered as singletons and initialised in the
  explicit start-up order in `L2.Host/Bootstrap/ServerBootstrap.cs`. That order is the dependency graph.
- Copies of reference SQL are kept as `const string` next to the code that owns them, and each copy names
  its source file and lines.
- Ported classes keep the reference's copyright header where the structure follows a specific Java class
  (see `NOTICE`).

## Running

```
dotnet build L2.sln
dotnet test L2.sln
dotnet run --project src/L2.Host -- --role both --run-seconds 10
dotnet run --project src/L2.Tools.DbInstaller -- help
```

`--run-seconds` stops the host after the given time. Without it the host runs until Ctrl+C.
