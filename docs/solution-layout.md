# Solution layout

## Projects

```
L2.sln
src/
  L2.Commons/            configuration, scheduler, database access, object ids, Rnd
  L2.Network/            empty until M1 (async socket framework)
  L2.LoginServer/        empty until M2
  L2.GameServer/         empty until M3 (nullable disabled file by file, see below)
  L2.GameServer.Rl/      empty until M8; the only project that will reference Grpc.*
  L2.Host/               single entry point: --role login|game|both
  L2.Tools.DbInstaller/  schema installer and maintenance checks
tests/
  L2.Commons.Tests/      unit tests for L2.Commons
  L2.Integration.Tests/  installer, start-up cleanup and SQL tests; database tests need L2_TEST_MYSQL
config/                  merged configuration tree (see configuration.md)
sql/                     schema copied from the reference (login/, game/) and maintenance/
docs/                    English documentation
```

The milestone plan calls for test projects for Network, LoginServer and GameServer as well. They are
created with their milestones (M1, M2, M3), not as empty shells now.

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
| `CA1848`, `CA1873` | all projects | Prefer `LoggerMessage` delegates and avoid evaluating log arguments when disabled. Both are hot-path rules. M0 logs only at start-up and on failures. Revisit in M3c, when the tick and movement code logs from hot paths. |
| `CA1707` | test projects | xUnit names read `Method_does_something_when_x` by convention. |

The list is reviewed at every milestone and should shrink. `NoWarn` is set in one line on purpose: MSBuild
does not reliably strip line breaks inside a property value.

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
