# Configuration

The C# server reads one merged configuration tree, `config/`. It replaces the two trees of the
reference server (`dist/login/config` and `dist/game/config`), which share file names and disagree on
several keys.

## Layout

| File | Contents | Origin |
|---|---|---|
| `Shared.ini` | Link port, datapack root, logging | new, `LoginPort` and `DatapackRoot` from `Server.ini` |
| `LoginServer.ini` | Login-only settings | `Server.ini` of the login tree |
| `GameServer.ini` | Game-only settings | `Server.ini` of the game tree |
| `Database.ini` | Connection and pool | rewritten, see below |
| `Threads.ini` | Scheduler sizes, per role | merged, `[Login]` and `[Game]` |
| `Network.ini` | Packet and buffer settings, per role where they differ | merged, `[Login]` and `[Game]` |
| `Interface.ini` | GUI settings. Not used: the port has no GUI. | copied from the game tree (identical in both), with one comment line added |
| `General.ini`, `Player.ini`, `Rates.ini`, `NPC.ini`, `FloodProtector.ini`, `IdManager.ini`, `GeoEngine.ini`, `Development.ini`, `Feature.ini` | game settings | copied unchanged; `FloodProtector.ini` and `Development.ini` have consumers since M13 (see below) |
| `AccessLevels.xml`, `ClassMaster.xml`, `SecondaryAuth.xml`, `Scripts.xml`, `default-ipconfig.xml`, `hexid.txt`, `chatfilter.txt` | game data | copied unchanged |
| `AdminCommands.xml` | administrative command rights | **trimmed to the commands the port implements**, because `AdminCommandBindingTests` keeps the file and the handler table equal in both directions (see [administration.md](administration.md)) |
| `Custom/*.ini` | optional features | the ones with a consumer in the reference, see below |

## Section rules

Keys above the first `[Section]` are global. A key inside the active section overrides the global value.
The active section is chosen by the role:

- `--role login` reads `[Login]`;
- `--role game` and `--role both` read `[Game]`. A process that hosts both halves shares one scheduler
  and one database pool, so it uses the game values for them.

A key missing from the active section falls back to the global value, and then to the default in code.

## Parser differences from `java.util.Properties`

The reference server reads its files with `Properties`. The port's `IniConfigReader` matches it for every
file in the tree, with these exceptions:

- Keys and values are trimmed on both sides. `Properties` keeps trailing spaces in values.
- No `\uXXXX` escapes and no backslash escapes. `C:\xampp\...` stays as written.
- Only `=` separates a key from its value. `Properties` also accepts `:` and whitespace.
- A trailing backslash continues a line, as in `Properties`. Comment lines are never continued.
- Sections are a port addition.
- A boolean value that does not parse yields the default, not `false`.
- A missing key is logged at Debug. An invalid value is logged at Warning and yields the default.
- Duplicate keys: the last one wins, as in `Properties`.

Every shipped `.ini` file parses without a warning; a test checks this.

## Database.ini

| Reference key | Port key | Notes |
|---|---|---|
| `URL` (JDBC) | `Host`, `Port`, `Database` | Separate keys. Session settings are fixed in code (`utf8mb4`, timeouts, no SSL). |
| `Login`, `Password` | `Login`, `Password` | Same meaning. |
| `MaximumDatabaseConnections` | `MaxPoolSize` | Clamped to 4..1000. Minimum idle is `max(MaxPoolSize / 10, 2)`. The login role uses 5. |
| `TestDatabaseConnections` | `TestDatabaseConnections` | `True` opens the whole pool at start-up. |
| `Driver` | none | The driver is fixed (MySqlConnector). |
| `BackupDatabase`, `BackupPath`, `BackupDays`, `MySqlBinLocation` | none | Backups are an operator task, not a server feature. |

The default `Database` is `l2jmobiush5_cs`, the C# copy. See [database.md](database.md).

## Threads.ini

The scheduler sizes: `ScheduledThreadPoolSize` and `InstantThreadPoolSize`. A value of `-1`, or any value
of zero or below, means automatic: four scheduled workers and two instant workers per processor. A
high-priority pool of `max(2, scheduled / 4)` is added only when both pools have more than two workers, so
the login role (2 and 2) has none. The reference server only treats `-1` as automatic.

`ThreadsForLoading` is kept in `[Game]` because the reference file has it there. The port does not read it.

## Network.ini

Three keys differ between the halves: `DropPackets` (login `False`, game `True`), `DropPacketThreshold`
(250 and 2500) and `ThreadPoolSize` (4 and 0). They are in `[Login]` and `[Game]`. The other keys are identical in both
reference files and stay global. The host reads the section its role selects, as it does for `Threads.ini`.

Read by `NetworkConfig` (M1), see [networking.md](networking.md) for what each one does:

| Key | Section | Notes |
|---|---|---|
| `ShutdownWaitTime` | global | Seconds to wait for connections to close during shutdown. |
| `ThreadPriority` | global | Reference scale 1-10, mapped onto three .NET priorities. |
| `DropPackets`, `DropPacketThreshold`, `ThreadPoolSize` | per role | See above. |
| `PacketBacklog` | global | **Added by the port.** Packets one client may have waiting. Default 256, minimum 1. |
| `ListenBacklog` | global | **Added by the port.** Pending connections per listening socket. Default 100. |

Not read by the port: `BufferSegmentSize` and every `BufferPool.*` key. The reference pools byte buffers by size, and the port
uses `ArrayPool<byte>`. The keys stay in the file so that it still matches the reference layout.

## Server.ini split

| Key | Went to | Reason |
|---|---|---|
| `LoginPort` (both files, 9014) | `Shared.ini` | Both halves use it: the login half listens on it, the game half dials it. |
| `DatapackRoot` (both files, `.`) | `Shared.ini` | Both halves read the same datapack. |
| `LoginHostname`, `LoginserverHostname`, `LoginserverPort`, login security and restart keys | `LoginServer.ini` | Login only. |
| `LoginHost`, `GameserverHostname`, `GameserverPort`, `PacketEncryption`, `RequestServerID`, HWID, name templates, restart keys | `GameServer.ini` | Game only. |

The two hostname keys keep their original names (`LoginHostname` in login, `LoginHost` in game). They are
different keys with different meanings, not one key with two spellings.

The game client listener reads `GameserverHostname`, `GameserverPort` and `AllowedProtocolRevisions` (`267;268;271;273`). `PacketEncryption`
must be `False` in this build: `True` stops the game half at start-up, because the game cipher is not wired in yet. See
[game-network-protocol.md](game-network-protocol.md).

The revival in the village reads `RespawnRestoreHP`, `RespawnRestoreMP` and `RespawnRestoreCP` (`Player.ini`, in per cent): the share of each
vital that a character gets back when it is revived, 65, 0 and 0 in the shipped file as in the reference. See
[game-network-protocol.md](game-network-protocol.md#death-and-the-village).

The character list reads `CharMaxNumber` (`GameServer.ini`, reference default `7`) and `DeleteCharAfterDays` (`Player.ini`, reference default
`1`; the shipped file says `7`). A deleted character is removed after that many days, and at once when the value is `0`.

Character creation reads `CnameTemplate` (`GameServer.ini`, a whole-name pattern, `.*` in the shipped file), `ForbiddenNames`
(`Player.ini`), `EnableVitality` and `StartingVitalityPoints` (`Player.ini`, capped at 20000), the five `Allow...` races of
`Custom/AllowedPlayerRaces.ini`, `EnableStartingTitle` and `StartingTitle` (`Custom/StartingTitle.ini`), and `StartX`, `StartY`,
`StartZ` (`Custom/Sandbox.ini`), which is where every new character is placed. An invalid `CnameTemplate` falls back to `.*`, as in the
reference, and the server logs a warning. `StartingLevel`, `StartingSP`, `StartingAdena` and `CustomStartingLocation` are not read: a new
character is level 1 with no skill points and no adena, at the sandbox point, as the shipped values give. See
[game-network-protocol.md](game-network-protocol.md#creation-screen-selection-and-deletion).

Skill learning reads `AutoLearnSkills` (`Player.ini`, reference default `False`). When it is off, a character that enters the world learns the
automatic skills of its class tree (`autoGet`), as the reference's `rewardSkills` does by default; when it is on, it learns every skill the tree offers,
the trainer ones included. `AutoLearnSkillsWithoutItems` is not read: the port does not keep the item a skill learn may ask for, so the trainer skills
are given without that check. See [game-network-protocol.md](game-network-protocol.md#enter-world).

The party reads `AltPartyRange`, `AltLeavePartyLeader` and the `PartyXpCutoff...` keys of `Player.ini`, and `RatePartyXp` and `RatePartySp` of
`Rates.ini`. The shipped `RatePartyXp` is 0, so a party of two or more shares no experience, as the shipped file gives. The keys, their defaults
and what they do are in [party.md](party.md#settings). The items read `RateExtractable` of `Rates.ini` (`ItemSettings`), the multiplier of the
counts an extractable item or a restoration gives; the shipped value is 1. See [items-enchant-henna.md](items-enchant-henna.md).

The death drops read `DisableMonsterDrops` of `Rates.ini`, `AutoLoot`, `AutoLootRaids` and `AutoLootHerbs` of `Player.ini`, and
`AutoDestroyDroppedItemAfter` and `MultipleItemDrop` of `General.ini` (`ItemSettings`). A monster killed by a character gives each rolled
item to that character when the matching automatic looting is on, and otherwise lays it on the ground near the corpse; the item on the ground
is removed after `AutoDestroyDroppedItemAfter` seconds, or stays when the value is 0. `AutoLootItemIds` and the flying rule are not read.
The shipped `Rates.ini` of this port sets `DisableMonsterDrops = False`, where the reference ships `True`: the sandbox shows the drops and the
pickup. A training run that must not litter the ground can set it back to `True` or turn on `AutoLoot`. See
[visibility.md](visibility.md#items-on-the-ground).

## Hardening keys

Since M13 three files that the earlier milestones copied without a consumer are read. Their meaning and the deviations are in
[hardening.md](hardening.md).

| File | Keys | Read by | Notes |
|---|---|---|---|
| `FloodProtector.ini` | `FloodProtector<Name>Interval`, `...LogFlooding`, `...PunishmentLimit`, `...PunishmentType`, `...PunishmentTime` for the fifteen names of the file | `FloodProtectorsConfig` | The interval is in ticks of 100 ms. The punishment type is `none`, `kick`, `ban` or `jail`; an unknown name is `none`. `PunishmentTime` is minutes. |
| `Development.ini` | `DebugClientPackets`, `DebugExClientPackets`, `DebugServerPackets`, `DebugUnknownPackets`, `ExcludedPacketList` | `PacketDebugSettings` | `ExcludedPacketList` is comma-separated and matched against packet class names without `Packet`. |
| `SecondaryAuth.xml` | `enabled`, `maxAttempts`, `banTime`, `recoveryLink`, `forbiddenPasswords/password` | `SecondaryAuthConfig` | Validated against `data/xsd/SecondaryAuth.xsd`. `banTime` is minutes. |

`Development.ini`'s other keys (`LogServerLoadTimes`, `NoQuests`, `NoSpawns`, `ShowQuestLoadInLogs`, `ShowScriptLoadInLogs`,
`HtmlActionCacheDebug`) belong to systems the port does not have and are not read.

`LogDirectory` (`Shared.ini`) also decides where the GM audit writes: `{LogDirectory}/GMAudit/{gm}.txt`.

## Datapack keys
The game half reads these three keys of `General.ini`. Each one decides whether a `custom` subdirectory of the datapack is read. A custom file
replaces the base definition with the same key, so a switch that is off leaves the base definitions in place. The shipped values are all `True`.

| Key | File | Default | Meaning |
|---|---|---|---|
| `CustomItemsLoad` | `General.ini` | `False` | Reads `data/stats/items/custom`. |
| `CustomNpcData` | `General.ini` | `False` | Reads `data/stats/npcs/custom`. |
| `CustomSkillsLoad` | `General.ini` | `False` | Reads `data/stats/skills/custom`. |

The default is the reference's, which is what an absent key gives. See [data-layer.md](data-layer.md) for what each registry reads.

## Custom/

Only the `Custom/` files with a consumer in the reference tree are kept:
`AllowedPlayerRaces.ini`, `AutoPotions.ini`, `CancelReturn.ini`, `ClassBalance.ini`, `FreeMounts.ini`,
`NpcStatMultipliers.ini`, `RlBridge.ini` (verbatim, the Python trainer reads the same keys),
`ServerTime.ini`, `StartingLocation.ini`, `StartingTitle.ini`, `WarehouseSorting.ini`.

`WarehouseSorting.ini` is consumed in the reference by `FortManager`, a fortress class that is out of
scope. It is kept for the warehouse milestone (M9b) and may be dropped then.

`Sandbox.ini` is new. It holds the start and respawn point (82512, 148649, -3495), the sandbox radius, the on-demand mob roster used by admin
commands, and `PvpEnabled`, which is reserved for milestone O1. Since M12a the roster is read: `AdminSpawn` refuses a template outside it. The radius is
read into the configuration but no command uses it yet (see [administration.md](administration.md)).

The other `Custom/` files are dropped with their features: siege, clan hall, Olympiad (kept in O2), PvP
rewards (O1), fake players, offline trade, premium, and so on.

## Kamael

Kamael is not ported. `AllowKamael` is removed from `AllowedPlayerRaces.ini`. The race value stays in the
data so that item and skill files still parse, but no character can be created with it.

## Added keys

| Key | File | Default | Meaning |
|---|---|---|---|
| `LogLevel` | `Shared.ini` | `Information` | `Trace`, `Debug`, `Information`, `Warning`, `Error` or `Critical`. |
| `LogDirectory` | `Shared.ini` | `log` | Daily log files, kept for 14 days. |
| `SpawnRoster` and the others | `Custom/Sandbox.ini` | see the file | See above. |

A seed for the server's random generator is not in the tree yet. The reference has none, and the parity
comparisons of milestone M11 need one. The key will be added with that milestone.

## Login and link keys

The login half reads `LoginServer.ini` as one file without a section, and the link port from `Shared.ini`. The keys and their
defaults are in [login-server.md](login-server.md#configuration). The game half reads the link keys of `GameServer.ini` and
`ServerGMOnly` of `General.ini`.

| Key | File | Default | Meaning |
|---|---|---|---|
| `LoginPort` | `Shared.ini` | `9014` | The link port. Both halves read it. |
| `LinkRetryMin` | `GameServer.ini` | `1` | Seconds before the first retry of the link. It doubles. |
| `LinkRetryMax` | `GameServer.ini` | `30` | The longest wait between two retries of the link, in seconds. |
| `LoginHost` | `GameServer.ini` | `127.0.0.1` | Where the game half connects. |
| `RequestServerID` | `GameServer.ini` | `1` | The id asked for when `hexid.txt` names none. |
| `ServerListType`, `ServerListAge`, `ServerListBrackets` | `GameServer.ini` | `Free`, `0`, `False` | The server list entry. The type names are `normal`, `relax`, `test`, `nolabel`, `restricted`, `event`, `free`. |
| `ServerGMOnly` | `General.ini` | `False` | Starts the server in GM-only mode. |
| `Network.ini` `[Login]` section | `Network.ini` | see the file | The login half's packet pipeline. The game half reads `[Game]`. |

Three files are read by name, not by key:

- `data/servername.xml`, under `DatapackRoot`, names the ids 1 to 127. It is copied from the reference's `dist/login/data/`.
- `config/banned_ip.cfg` holds the banned addresses, one `IP [milliseconds]` per line.
- `config/hexid.txt` holds the game server's `HexID=` and `ServerID=`. It is written after the first accepted registration, and
  it is never overwritten.

`config/ipconfig.xml` is read for the game server's address table when it exists; otherwise `config/default-ipconfig.xml` is.
The last entry of the table is `0.0.0.0/0` with the root element's `address`, as in the reference.

## World keys

The game half reads these keys of `General.ini`. They are the grid options of the reference, with the same names and defaults.
The meaning of each is in [world-model.md](world-model.md#activation).

| Key | File | Default | Meaning |
|---|---|---|---|
| `GridsAlwaysOn` | `General.ini` | `False` | Keeps every region active, so no AI is switched off. |
| `GridNeighborTurnOnTime` | `General.ini` | `1` | Seconds before the neighbours of a newly active region are turned on. |
| `GridNeighborTurnOffTime` | `General.ini` | `90` | Seconds before an emptied neighbourhood is turned off. |

The rest of the instance and time keys of `General.ini` (`RestorePlayerInstance`, `EjectDeadPlayerTime`, `DefaultFinishTime`) are
not read yet. The first is read by the character entry in M3d, the second by death in M3d, and the third by the instance timers, which
the port does not have.
