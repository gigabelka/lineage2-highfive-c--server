# Overview

The C# port of the L2J Mobius CT 2.6 High Five server, built to run the reference Python trainer unchanged.
The full plan, with its decisions and exit criteria, is [PLAN.md](../PLAN.md). This page holds the current
status and the size estimates the plan asks for.

## Status

| Milestone | State |
|---|---|
| M0 Foundation | Done in code. Documentation written. CI not yet run on GitHub. |
| M1 to M13, O1, O2 | Not started |

M0 delivers: the solution with its analyzer posture; the INI reader with sections; the duration grammar;
the scheduler on worker threads; the object-id allocator; the start-up database cleanup copied from the
reference; the merged configuration tree; the schema copy and installer with its three modes; the Kamael
preflight and operator script; the host with ordered start-up and role selection; and tests (119 in all; 12 of them need a database, and all 119 pass on a live MariaDB).

## What M0 found in the reference

- The reference database `l2jmobiush5` lacks 7 of the 10 indexes declared by its own SQL. The installer
  reports them and does not create them in `existing` mode. See [database.md](database.md).
- The plan said the MIT header is on every `ref:java/**/*.java` file. It is on 1014 of 1994. [NOTICE](../NOTICE)
  carries the notice for the whole port.
- The plan listed 26 `.ini` files and 46 `Custom/` files for the game tree. There are 23 and 45.
- The reference's `Database.ini` and its documentation disagree on whether login and game use one schema.
  The shipped configuration uses one. The port follows the configuration.

## Size estimates

Working days, one developer. These are first estimates made before each milestone, with the wide bands the
plan asks for on M4a and M6d. The **actual** column is filled in at each milestone boundary.

| Milestone | Estimate | Actual |
|---|---|---|
| M0 Foundation | 4 to 6 | in progress |
| M1 Crypto and network | 4 to 6 | |
| M2 Login server and link | 8 to 12 | |
| M3a Bootstrap and world | 5 to 8 | |
| M3b Dynamic instances | 4 to 6 | |
| M3c Game time and movement | 6 to 9 | |
| M3d Enter world | 8 to 12 | |
| M4a XML dialect | 15 to 25 | |
| M4b Registries | 6 to 10 | |
| M5 Stats and combat | 10 to 15 | |
| M6a Skills core | 10 to 15 | |
| M6b Party | 3 to 5 | |
| M6c Target handlers | 5 to 8 | |
| M6d Effect handlers | 20 to 35 | |
| M7 Mobs, guards and sandbox | 10 to 15 | |
| M8 Bridge contract minimum | 5 to 8 | |
| M9a Items contract minimum | 6 to 10 | |
| M9b Enchant, henna, warehouse | 8 to 12 | |
| M10a Servitors | 4 to 6 | |
| M10b Pets | 6 to 8 | |
| M11 Full bridge and parity | 10 to 15 | |
| M12a Admin registries | 6 to 8 | |
| M12b Admin rest | 6 to 10 | |
| M13 Hardening and release | 8 to 12 | |
| O1 PvP, PK, duel | 15 to 25 | |
| O2 Olympiad | 20 to 30 | |

## Documents

- [solution-layout.md](solution-layout.md): projects, packages, analyzer rules and their suppressions.
- [configuration.md](configuration.md): the merged `config/` tree and how it differs from the reference.
- [database.md](database.md): preparing the C# schema copy, the installer modes, and the Kamael check.
- [ci.md](ci.md): the workflow and what it runs.
