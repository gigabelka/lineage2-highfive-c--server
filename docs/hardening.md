# Hardening and release

The parts of M13 that make the sandbox safe to run unattended: the flood protectors, the second password, the packet-debug switches, the GM
audit, the ordered stop and the start-up report. The reference files are named in the headers of the ported classes; the licensing of the
second-password ones is the open decision of PLAN.md (*Licensing*), and `NOTICE` records it.

## Flood protectors

`FloodProtector.ini` is read by `FloodProtectorsConfig` (`src/L2.GameServer/Security/`). The file declares fifteen protectors; each has an
interval in server ticks (100 ms), a log switch, and a punishment with its limit and duration. The port keeps the reference's defaults and
names, for example `CharacterSelectFloodProtector`.

`FloodProtectorAction` allows one request per interval, counts the requests it refuses within that interval, and applies the punishment when the
count reaches its limit:

| Punishment | What the port does |
|---|---|
| `none` | Refuses the request and counts it. |
| `kick` | Closes the connection; the character is saved, as any disconnect saves it. |
| `ban` | Sends the reference's `TempBan` to the login half, which stores the ban in `account_data` and bans the address, and then closes the connection. |
| `jail` | The port has no jail. The client is kicked and the reason is logged; the difference is deliberate. |

A character whose access level is a game master is never refused, as in the reference. The check reads `AccessLevels.xml` through the
administrator's data, so it uses the configured level, not a hard-coded number.

The protectors are consulted where the packet exists in the port:

| Protector | Packet | Where |
|---|---|---|
| Character select | `CharacterSelect` | `GameClient.SelectCharacter` |
| Server bypass | `RequestBypassToServer` | `GameClient.Bypass` |

The other thirteen are read from the file and kept on the client, but no ported packet consults them yet: the item, drop, trade, mail, multisell
and player-action packets are not ported (M9b, M10b and the optional milestones), and the reference itself never consults `GlobalChat`,
`HeroVoice`, `RollDice` or `ItemPetSummon` in the code. The settings are still parsed and tested, so a later packet can use them without touching
the configuration.

`FloodProtectorActionTests` covers the interval, the zero interval, the game-master immunity, each punishment and the log-once rule; it also
asserts the values of the shipped file and the defaults of an absent one.

## Second password

`config/SecondaryAuth.xml` is the reference's file, validated against `data/xsd/SecondaryAuth.xsd`, and read by `SecondaryAuthConfig`. It holds:

- `enabled` — the feature is off in the shipped file;
- `maxAttempts` — the number of wrong answers that bans the account; zero bans on the first wrong answer, which is what the reference's
  comparison does, whatever its comment says;
- `banTime` — the ban in minutes;
- `recoveryLink` — shown by the client;
- `forbiddenPasswords` — the six-digit values the client itself refuses.

The password and the wrong-answer count are the `account_gsdata` rows `secauth_pwd` and `secauth_wte` of the account, as in the reference.
`SecondaryPasswordAuth` holds the rules: six to eight digits, not in the forbidden list, hashed with the login password's SHA-1 + Base64
(`PasswordHasher`). The password is read when the login half accepts the play request, **before** the character list is sent, so a client cannot
name a character whose password state is still unread; a direct `CharacterSelect` before the read is ignored.

The client packets are the reference's extended ones, `0xD0` with `0x93` (`RequestEx2ndPasswordCheck`), `0x94` (`RequestEx2ndPasswordVerify`) and
`0x95` (`RequestEx2ndPasswordReq`), dispatched in the Authenticated state. The server answers with the first extended packets of the port:
`0xFE` with `0xE5` (`Ex2ndPasswordCheck`), `0xE6` (`Ex2ndPasswordVerify`) and `0xE7` (`Ex2ndPasswordAck`).

| Event | Answer |
|---|---|
| The selection is opened and the feature is on and the account has a password | `Ex2ndPasswordCheck(PASSWORD_PROMPT = 1)` |
| The selection is opened and the account has no password | `Ex2ndPasswordCheck(PASSWORD_NEW = 0)` |
| The feature is off or the account already answered | `Ex2ndPasswordCheck(PASSWORD_OK = 2)` |
| A right password | `Ex2ndPasswordVerify(PASSWORD_OK = 0, wrong)` |
| A wrong password below the maximum | `Ex2ndPasswordVerify(PASSWORD_WRONG = 1, wrong)` |
| A wrong password at the maximum | The account is banned through `TempBan`, and the connection closes with `Ex2ndPasswordVerify(PASSWORD_BAN = 2, max)` |
| A first password, or a change, that succeeds | `Ex2ndPasswordAck(SUCCESS = 0)` |
| A pattern the client refuses | `Ex2ndPasswordAck(WRONG_PATTERN = 1)` |

Deliberate differences, all recorded from reading the reference:

- **No mail.** The reference also asks the login half to send the account a mail with the recovery link. The port reads and drops `SendMail` on the
  link, so the mail is not sent; the client still has the link from the configuration.
- **A failed read disconnects.** The reference logs a failed read of the account rows and continues with no password. The port logs it and
  disconnects the client, so a database error is not taken for an account that may set a new password.
- **The ban reaches the login half.** This needed one new game-to-login packet, `TempBan` (`0x0A`). The login half already parsed it; the game half
  did not write it.

`SecondaryAuthTests` covers the dialog, the save, the pattern rules (the shipped forbidden list included), the right and wrong answers, the ban
at the maximum, the change, the read-before-use rule and the shipped and a custom file.

## Packet-debug logging

`Development.ini` now has consumers: `PacketDebugSettings` reads `DebugClientPackets`, `DebugExClientPackets`, `DebugServerPackets`,
`DebugUnknownPackets` and `ExcludedPacketList`.

- A client packet that the table knows is logged at Debug when it is parsed, in the normal or the extended table as the switch says.
- A server packet is logged at Debug when it is queued. The network layer has one new hook, `Client.OnPacketQueued`, which does nothing for the
  login protocol.
- The excluded list carries the reference's names. The port matches them against the packet class name without its `Packet` suffix, so
  `MoveToLocation` excludes `MoveToLocationPacket`.
- `DebugUnknownPackets` turns off the line of `IgnoredPacketLog` but not the record: the shutdown report still lists what was ignored.

All five switches are off by default except `DebugUnknownPackets`, as in the shipped file.

## GM audit

`GMAudit` writes one file per game master under `{LogDirectory}/GMAudit/`, with the reference's line
`timestamp>gm>action>target>parameters`, and replaces the characters the reference forbids in a file name with underscores. A failed write is
not returned to the command: it is not allowed to turn an administrative action into a failure after it ran.

The port audits in `AdminCommandHandler`, once per accepted command, rather than in every command class as the reference does. The consequences:

- no command can forget the audit;
- the dispatcher does not know which character a command line names, so `target` is empty and the whole arguments are written as `parameters`.

`GMAuditTests` covers the format, the append, the sanitation and the per-name file.

## Ordered stop

`ShutdownCoordinator` (`src/L2.GameServer/Hosting/`) is registered last and therefore stops first, before every other hosted service, while the
scheduler and the database are still up. Its phases run in order:

1. **bridge** — `RlBridgeServer.StopAsync` removes the agents the bridge owns and stops listening, so no trainer call races the save.
2. **clients** — `GameClientHost.StopAsync` stops accepting, disconnects every client, waits for them to close and therefore for every character
   to be written, and then reports the ignored opcodes of the run.

After the phases the host stops the remaining hosted services in the reverse of their registration order: the link, the world's task managers,
and finally the login half. The connection factory is disposed with the container, after every hosted service.

The two services also stop on their own later in the sequence. Both stops are idempotent: the bridge finds its web application gone, and the
client host finds the listener exchanged to null and reports the ignored packets once. A phase that throws is logged and the next phase still
runs, so a broken bridge cannot stop the characters from being saved.

`ShutdownCoordinatorTests` covers the order, the failing phase and the second stop.

## Start-up report

`StartupReport` is the last hosted service and logs one block after everything is up:

- the role, the configuration section, the datapack root and the database;
- the datapack totals: items, skill levels, NPC templates, hennas, pets, armour sets, categories;
- the world: objects, players, instances, zones and the game time;
- the access levels and the administrative command rights;
- the client listener and the protocol revisions, and the training bridge or that it is disabled;
- the free object ids.

Reading the datapack totals loads the registries that the port otherwise loads on first use. That makes the start-up about 3 seconds longer
(the 65,965 skill levels are the bulk) and turns a broken datapack file into a start-up failure instead of a failure at the first cast. That is
the intended trade for a release build.

## Opcode coverage

`IgnoredPacketLog` records every packet and reason the dispatch table ignores, and, since M13, `Snapshot()` returns them. The client host logs
the list at shutdown under `Opcode review:`, one line per packet and reason.

The plan bounds this milestone by what a client actually sent. **No real client session has been run** (there is no client on this machine), so
the list is empty and the exit check cannot be closed by observation. What the port can state is the other direction, and
[appendix-b-client-packets](appendix-b-client-packets.md) lists it: every opcode the port implements, and the families of the reference's
opcodes that the port knowingly ignores because their subsystem is out of scope. A client session against this build is the remaining check;
until then the `Opcode review:` block of a run is the record to read.

The first client session (2026-11-04) has been run, and it logged four ignored packets: `0xD0 0x0001`, `0xD0 0x0021`, `0xA6` and `0xD0 0x0024`.
A second session added `0xD0 0x003D`. All five are now answered, as [appendix B](appendix-b-client-packets.md#observed-in-the-first-client-sessions-2026-11-04)
describes, and no longer reach the ignored list. A third session (00:22) showed that `0xD0 0x0001`, `0x0021` and `0x003D` come in the `Entering` state, before the
enter-world packet; those three are read in both states. The sessions were short, so the list is not yet the whole of what a client sends.

## Found on the way

Writing [appendix C](appendix-c-server-packets.md) showed that `UserInfo` wrote zero in the ten fields after the paperdoll — P. Atk., both attack
speeds, P. Def., evasion, accuracy, the critical rate, M. Atk., M. Atk. Spd. and M. Def. — although [combat-and-formulas.md](combat-and-formulas.md)
and [game-network-protocol.md](game-network-protocol.md) say they come from the calculators. They now do, in the reference's order. The client check
of the values is still not run.

## Tests and checks

- `FloodProtectorTests`, `SecondaryAuthTests`, `GMAuditTests`, `ShutdownCoordinatorTests` in `L2.GameServer.Tests`.
- `dotnet build L2.sln -warnaserror` is clean.
- The whole solution passes its tests, including the 23 database tests when `L2_TEST_MYSQL` points at MariaDB.
- `dotnet run --project src/L2.Host -- --role both --run-seconds 8` starts the login half, the link, the world, the client listener and the
  bridge, writes the start-up report, and stops through the two ordered phases and then the rest. The run is the check of the coordinator; a
  shutdown **under load** with a client and a trainer connected is not run, because neither the client nor a long trainer run is available here.
- The trainer's `python -m human.smoke_test` runs unchanged against the build (exit 0, `world_objects=19`, `agents=4`, `tracked_npcs=15`, cleaned
  up). It exercises the bridge, not the client packets, so it does not close the opcode check.
