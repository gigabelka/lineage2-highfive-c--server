# Login server

The login half of the host: the client's connection on port 2106, the checks of an account, the server list, and the
play request. The link to the game servers is in [interserver-protocol.md](interserver-protocol.md). The reference is
`ref:java/org/l2jmobius/loginserver/`; each class names its Java file in its header.

## Start-up

`ServerBootstrap` checks the database first. Then the login half starts in this order, each step as a hosted service of
the host:

1. The game server registry is loaded from `gameservers` (`LoginServerHost.StartAsync`).
2. The link listener binds `LoginHostname:LoginPort` (`127.0.0.1:9014` in the shipped files).
3. The client listener binds `LoginserverHostname:LoginserverPort` (`0.0.0.0:2106`).
4. The stale-session purge is scheduled every five minutes.

A failure at any step logs a critical error, sets exit code 1 and stops the host. The RSA pool of ten pairs is created when
the host registers the login half. The reference also generates ten RSA-512 pairs in its game server table, and never uses
them; the port does not create them.

## Configuration

| Key | File | Default in code | Shipped |
|---|---|---|---|
| `LoginserverHostname`, `LoginserverPort` | `LoginServer.ini` | `0.0.0.0`, `2106` | the same |
| `LoginHostname` | `LoginServer.ini` | `127.0.0.1` | the same; the bind address of the link |
| `LoginPort` | `Shared.ini` | `9014` | `9014`. The reference's code default is 9013 and its shipped file is 9014. |
| `AcceptNewGameServer` | `LoginServer.ini` | `true` | `True` |
| `ShowLicence` | `LoginServer.ini` | `true` | `True`. Off means no `LoginOk`; the server list follows the login. |
| `AutoCreateAccounts` | `LoginServer.ini` | `true` | `True` |
| `LoginTryBeforeBan` | `LoginServer.ini` | `5` | `999` |
| `LoginBlockAfterBan` (seconds) | `LoginServer.ini` | `900` | `90000` |
| `EnableFloodProtection`, `FastConnectionLimit`, `NormalConnectionTime`, `FastConnectionTime`, `MaxConnectionPerIP` | `LoginServer.ini` | off, `15`, `700`, `350`, `50` | off, the same values. They apply to the link listener only, as in the reference. |
| `data/servername.xml` | `DatapackRoot` | `./data/servername.xml` | the names of ids 1 to 127 |
| `config/banned_ip.cfg` | fixed name | no bans | a file with comments only |

`LoginRestartSchedule` and `LoginRestartTime` are read by the reference's restart task. The port does not have that task
yet, so they have no effect.

## Client connection

The first packet is `Init`, and the client is in the state `Connected`. A packet that comes in the wrong state is ignored, as in the
reference. The state is checked when the packet runs, in arrival order, so a request that follows another one sees its effect.

| Opcode | Packet sent by the client | Accepted in state | Effect |
|---|---|---|---|
| `0x07` | `AuthGameGuard`: session id, four zero words | `Connected` | A wrong session id gets `LoginFail(0x15)` and closes. A right one moves the client to `AuthedGg` and gets `GGAuth`. |
| `0x00` | `RequestAuthLogin`: one RSA block (old format) or two (new) | `AuthedGg` | The login and password are read from the decrypted block. See [Login checks](#login-checks). |
| `0x05` | `RequestServerList`: the login pair | `AuthedLogin` | `ServerList`, or `LoginFail(0x15)` when the pair does not match. |
| `0x02` | `RequestServerLogin`: the login pair and the server id | `AuthedLogin` | `PlayOk`, or `PlayFail(0x0F)` and a close. |

The reference declares `0x0E` (the privacy agreement check) and `0x0F` (the agreement) without a parser, so it ignores them too.
The port does the same.

| Opcode | Packet sent by the server | Payload (after the opcode) |
|---|---|---|
| `0x00` | `Init` | session id (int), `0x0000C621` (int), scrambled modulus (128 bytes), four constant words, Blowfish session key (16 bytes), a zero byte. 170 bytes in all. |
| `0x0B` | `GGAuth` | session id, four zero words |
| `0x01` | `LoginFail` | reason (byte). It does not close the connection. |
| `0x02` | `AccountKicked` | reason (int). It closes the connection. |
| `0x03` | `LoginOk` | the login pair (two ints), then `0`, `0`, `0x3EA`, `0`, `0`, `0`, sixteen zero bytes |
| `0x04` | `ServerList` | see [Server list](#server-list) |
| `0x06` | `PlayFail` | reason (byte). It closes the connection. |
| `0x07` | `PlayOk` | the play pair (two ints) |

The first packet is encrypted with the static phase of the login cipher and every later one with the session key. The
checksum and padding rules are those of [cryptography.md](cryptography.md).

## Login checks

`LoginController.AuthenticateAsync` runs the checks in the order of the reference's `tryCheckinAccount`:

1. The login is lower-cased. The account is looked up. If none exists and `AutoCreateAccounts` is set, the account is created
   with the password's hash and access level 0. Otherwise the attempt is a failure.
2. The password's hash is compared with the stored one. A mismatch is a failure. A failure adds one to the count of the
   address; when the count reaches `LoginTryBeforeBan` the address is banned for `LoginBlockAfterBan` and the count is
   cleared. A success clears the count.
3. An access level below zero is `Banned`: `AccountKicked(0x20)`.
4. The address rules of `accounts_ipauth` must allow the address. A refusal is `LoginFail(0x16)`.
5. The login time and address are recorded, even when the login is refused later, as the reference does.
6. A game server that reports the account as in game gets `KickPlayer`, and the client gets `LoginFail(0x07)`.
7. A second login of an account that already has a session is refused with `LoginFail(0x07)`, and the first session is
   removed with the same reason. The reference does the same.
8. Otherwise the session key is created and the game servers are asked for the account's characters.

The password is hashed as Base64 of SHA-1 of the UTF-8 bytes, as in the reference. The login block's strings are read as
UTF-8 and trimmed of every character up to and including the space, which also removes the NUL padding.

## Server list

The list shows each server of the registry, in id order, with its address for the client's subnet, its port, its players,
and its status. A server in GM-only mode is hidden from clients below access level one. A server shows as down to a client
below access level zero, and to a client at level zero when the server is in GM-only mode. The characters of the account are
listed per server from the last `ReplyCharacters` of each game server.

The list does not wait for the game servers' replies, as the reference does for up to half a second. A server that has not
replied yet shows no characters.

## Play request

`RequestPlayAsync` admits the client when the server is authenticated and `CanLogin` allows the access level. A change of
server is stored in `accounts.lastServer`. The session is marked as joined. A joined session is not removed when the client
disconnects, because the game server finishes the login with `PlayerAuthRequest`.

`CanLogin` refuses a server that is down or not authenticated. A server in GM-only mode, or one with as many players as its
maximum, admits only access level above zero.

## Sessions

| Event | Result |
|---|---|
| The client disconnects before it joined a server | The session is removed. |
| A game server reports `PlayerInGame` | The session of each account is removed. |
| A game server reports `PlayerLogout` | The session of the account is removed. |
| A game server sends `PlayerAuthRequest` with the play pair | The session is removed and the game server gets `PlayerAuthResponse(true)`. |
| Five minutes pass without joining a server, or the client is gone | The session is removed by the purge. A client still connected gets `LoginFail(0x15)`. |

## Bans

`config/banned_ip.cfg` holds `IP [milliseconds]` lines. A line without a duration, or with zero, is a permanent ban. A
ban is checked for the exact address and, for IPv4, for the wildcard forms `a.b.c.0`, `a.b.0.0` and `a.0.0.0`. An address
that is already banned is not extended by a later ban.

A banned address is disconnected before `Init` is sent. The reference sends a `LoginFail` first, which uses up the static
phase of the cipher, and the port does not reproduce that. A game server's `RequestTempBan` bans the address until an
absolute time, and sets `ban_temp` on the account. The reference adds that absolute time to the current time, which makes the
ban last effectively forever; the port uses the time as it is sent.

## Deviations from the reference

- The login reply is not held back for the characters. `ServerList` is built from what is known at that moment.
- A ban of an address is checked before `Init`, and the connection closes without a packet. See [Bans](#bans).
- The session values and the session id come from `RandomNumberGenerator`. The reference uses a generator that is not
  cryptographic.
- The account is looked up with the login in lower case. The reference's auto-create stores the login as typed.
- The `ban_temp` comparison is numeric. The reference compares strings.
- The age in the server list comes from the game server's status. The reference writes zero.
- The password change's messages are the reference's; the change itself compares the current hash in the `UPDATE`, as the
  reference does.
- The link listener's flood limits apply only when `EnableFloodProtection` is set.

## Not in M2

- The characters of an account: the game half answers `RequestCharacters` with an empty reply until the character store
  exists (M3d).
- The global login status (`DOWN`, `GM_ONLY`), which the reference sets from its administration console. The port keeps
  every server's own status only.
- The restart schedule of the login half.
- The admin commands that change accounts. `ChangeAccessLevel` and the temporary bans from the game are implemented; the
  commands that call them are M12.
