# Overview

The C# port of the L2J Mobius CT 2.6 High Five server, built to run the reference Python trainer unchanged.
The full plan, with its decisions and exit criteria, is [PLAN.md](../PLAN.md). This page holds the current
status and the size estimates the plan asks for.

## Status

| Milestone | State |
|---|---|
| M0 Foundation | Done in code. Documentation written. CI not yet run on GitHub. |
| M1 Crypto and network | Done in code on branch `m1-crypto-network`, pushed to origin. Tests green, including the database tests on MariaDB 10.4.32. Documentation written. One exit point is partly met: the hash format is checked on the real rows, the value cannot be checked without a password (see below). |
| M2 to M13, O1, O2 | Not started |

M1 delivers: the Blowfish engine with the protocol's word order; the checksum and the XOR pass; the login cipher with its
static and session phases; the game cipher with its rolling counter; the modulus scramble and raw RSA without padding; the
password hash; and the transport. The transport is a listener, a client with a read loop and a write loop, frames, a packet
executor that keeps each client's packets in order, backpressure per client, the drop rule and the close rules. The host reads
`Network.ini` for the role but does not start a listener yet; that is M2. Tests: 119 in `L2.Commons.Tests`, 63 in
`L2.Network.Tests`, and 34 in `L2.Integration.Tests`, of which 13 skip without a database. All 216 pass with the database
running (MariaDB 10.4.32, XAMPP), and the database tests leave only `l2jmobiush5` and `l2jmobiush5_cs` behind.

Exit check for SHA-1+Base64: the plan asks for it to be verified against a real row of `accounts`. A stored row holds only the
hash, so a value check needs a known password. `AccountPasswordTests` reads `l2jmobiush5_cs.accounts` with SELECT and checks the
format of each row. The copy holds 2 rows, and both are 28-character Base64 values. The value of those hashes is not checked,
because no password for them is known.

## What M1 found in the reference

- `ref:docs/02-networking-engine.md` says a frame with a declared length of two or less disconnects the client. The code
  skips it as a keep-alive. The port follows the code.
- `ref:docs/03-cryptography.md` says every caller pads to a whole block with a full block when aligned. That is true for the
  login client. The server link pads only when the length is not already a multiple of eight.
- `Client.write` swallows every exception, and `WritablePacket.writeHeader` casts the frame length to `short`. The port logs
  both and refuses to send an oversized frame.
- `LoginClient.close(LoginFailReason)` sends `LoginFail` and does not close the connection. The login protocol must not copy
  that ordering (see [networking.md](networking.md)).
- The reference's packet pool does not preserve the order of one client's packets. The port does.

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
