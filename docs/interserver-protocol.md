# Inter-server protocol

The link between the login half and the game half. It is a real TCP connection on `127.0.0.1:9014`, with the reference's
framing and key exchange, so the two halves stay protocol-compatible and can run in different processes or on different
machines. The code is `L2.Network/Link/LinkCodec.cs` (framing), `L2.LoginServer/Link/` (the login half) and
`L2.GameServer/Link/` (the game half).

## Framing

A frame is a two-byte little-endian length that counts the header, then the body. The body is encrypted with Blowfish in
ECB mode, word order as the reference's (little-endian halves). The payload of a packet is its opcode and fields. Before
encryption the body is:

1. the payload,
2. a four-byte checksum slot,
3. zero padding up to a multiple of eight, added only when the length is not already one,
4. the checksum: the XOR of all little-endian dwords except the last, written into the last four bytes.

The receiver decrypts the body, checks the checksum over the whole body, and reads its fields from the front. The padding
and the slot are ignored. A body that is empty or not a multiple of eight is a protocol error. The reference's frame limit is
65,535 bytes including the header, and the port refuses to send a larger frame.

The reference pads the link's bodies only when needed, while the client's packets always receive a full block. Both
receivers accept either, so the difference matters only to a sender that copies the other path.

## Key exchange

Both halves start with the same key, `_;v.]05-31!|+-%xT!^[$` followed by a NUL byte: 22 bytes, with the NUL part of
the key.

1. The login half sends `InitLS` under the initial key.
2. The game half generates forty random bytes, none of them zero, and encrypts them as one RSA block with the login half's
   modulus, public exponent 65537, no padding. It sends the block as `BlowFishKey` under the initial key.
3. Both halves switch to the forty-byte key. The login half switches when it reads `BlowFishKey`; the game half switches
   after it has written it. From then on every frame, in both directions, uses the new key.
4. The game half sends `GameServerAuth` under the new key.

The login half's RSA pair is picked at random from the pool of ten for each link. The key the login half decrypts has its
leading zero bytes removed, because the RSA output is padded to the modulus length.

## Login half to game half

| Opcode | Packet | Payload |
|---|---|---|
| `0x00` | `InitLS` | revision (int, `0x0106`), modulus length (int), modulus in Java's form (`toByteArray`: 129 bytes with a leading zero when the top bit is set) |
| `0x01` | `LoginServerFail` | reason (byte). It closes the link after it. |
| `0x02` | `AuthResponse` | assigned server id (byte), name (UTF-16LE, zero-terminated) |
| `0x03` | `PlayerAuthResponse` | account (string), accepted (byte) |
| `0x04` | `KickPlayer` | account (string) |
| `0x05` | `RequestCharacters` | account (string) |
| `0x06` | `ChangePasswordResponse` | character name (string), message (string) |

Strings are UTF-16LE with a zero terminator. The reasons of `LoginServerFail` are 1 IP banned, 2 IP reserved, 3 wrong hex id,
4 id reserved, 5 no free id, 6 not authenticated, 7 already logged in.

## Game half to login half

| Opcode | Packet | Payload | Accepted |
|---|---|---|---|
| `0x00` | `BlowFishKey` | block length (int), RSA block | `Connected` |
| `0x01` | `GameServerAuth` | desired id (byte), accept alternate (byte), reserved (byte), port (short), max players (int), hex id length (int) and bytes, pair count (int), then per pair the subnet and the address (strings) | `KeyExchanged` |
| `0x02` | `PlayerInGame` | count (short), accounts (strings) | `Authenticated` |
| `0x03` | `PlayerLogout` | account (string) | `Authenticated` |
| `0x04` | `ChangeAccessLevel` | level (int), account (string) | `Authenticated` |
| `0x05` | `PlayerAuthRequest` | account (string), play pair (two ints), login pair (two ints) | `Authenticated` |
| `0x06` | `ServerStatus` | count (int), then count pairs of type and value (ints) | `Authenticated` |
| `0x07` | `PlayerTracert` | account, address, four hops (strings) | `Authenticated` |
| `0x08` | `ReplyCharacters` | account (string), count (byte), deletions (byte), deletion times (longs, Unix milliseconds) | `Authenticated` |
| `0x09` | `SendMail` | not used; read and dropped | `Authenticated` |
| `0x0A` | `RequestTempBan` | account, address (strings), ban time (long, absolute Unix milliseconds), reason flag (byte) and reason if set | `Authenticated` |
| `0x0B` | `ChangePassword` | login, character, current password, new password (strings) | `Authenticated` |

A packet in the wrong state, or an opcode the login half does not know, gets `LoginServerFail(6)` and closes the link.

`ServerStatus` attributes: `0x01` status (0 auto, 1 good, 2 normal, 3 full, 4 down, 5 GM only), `0x02` server type bits,
`0x03` brackets, `0x04` max players, `0x06` age limit. The reference's game half sends the age as `0x05`, which its login
half reads as the test-server flag and ignores. The port uses `0x06` on both sides, so the age shows.

The server type bits are normal `0x01`, relax `0x02`, test `0x04`, no label `0x08`, creation restricted `0x10`, event `0x20`
and free `0x40`. `ServerListType` in `GameServer.ini` names them, and unknown names are ignored.

## Registration

The login half decides a `GameServerAuth` as follows:

| Case | Result |
|---|---|
| The id is not in the registry | Accepted as a new row when `AcceptNewGameServer` is set; otherwise `WrongHexId`. |
| The id is registered with the same hex id and is linked | `AlreadyLoggedIn`. |
| The id is registered with the same hex id and is not linked | Accepted; the row is kept. |
| The id is registered with another hex id | With `AcceptNewGameServer` and `AcceptAlternateID`, the lowest id of `servername.xml` that no row holds is taken, and that is a new row. Otherwise `WrongHexId`. |
| No id is free for the alternative | `NoFreeId`. |

The reference's rule for an unknown id also checks nothing about the alternate flag; the port does the same. The reference's
documentation says the flag is needed for an unknown id too, which is wrong for the code.

After the registration the login half sends `AuthResponse`, and the game half sends its `ServerStatus`. Until a status
arrives the server is down in the registry. The row is inserted into `gameservers` only when the registration is new; the host
address is the first table entry whose subnet holds `0.0.0.0`, or empty when there is none.

## Game half identity

`hexid.txt` holds `HexID=` (the signed base-16 text, as the reference keeps it) and `ServerID=`. When the file names a server
id, the game half asks for that id; otherwise it asks for `RequestServerID` and creates a random hex id of sixteen non-zero
bytes. The file is written after the first accepted registration, and never overwritten. After every registration the game
half asks for the id it was given, so a reconnect does not register a second server.

The shipped file holds `HexID=-2ad66b3f483c22be097019f55c8abdf0` and `ServerID=2`, which matches the row the schema seeds.

## Link lifecycle

The game half's `GameLinkHost` connects, runs the handshake, and then keeps the link until it ends. When the link ends or the
connection is refused, it waits and tries again. The wait starts at `LinkRetryMin` seconds and doubles up to `LinkRetryMax`;
a successful registration resets it. The keys are in `GameServer.ini`, with the values 1 and 30 seconds.

On the login half, when the link ends the server is marked down, its status is reset, and the accounts it reported as in game
are cleared. The reference leaves the set on the dead thread and stops reading it, which has the same effect for the login.

## Deviations from the reference

- The login half's link listener runs on the async sockets of the framework, with one session per connection and one writer
  loop per session. The reference blocks a thread per connection.
- A body that is empty or is not a whole number of blocks closes the link before it is decrypted.
- A checksum failure, a malformed packet or a wrong key closes only that link. The reference's checksum failure returns from
  the read loop without closing the socket.
- The game half's wait between attempts doubles; the reference waits five seconds.
- `RequestCharacters` is answered with an empty `ReplyCharacters` until the character store exists (M3d).

## Reference errors not carried over

- The reference's game half sends the `ServerStatus` age as `0x05`, while its login half reads `0x06` as the age and `0x05` as
  the test-server flag. The age is therefore never shown by the reference.
- The reference's cryptography notes say every caller pads with a full block when the length is already aligned. That is the
  login client's rule. The link pads only when needed.
- The reference's `banned_ip.cfg` comment says the second column is an expiry time. The code reads it as a duration in
  milliseconds, and so does the port.
- The reference's game-side `RequestServerID` default is 0. The shipped file sets 1, and the port uses 1 as the default.

## Not in M2

The order of the play and login pairs in the game client's own packet is the reference's: the play pair comes second there. That
order is checked when a game server takes a client into the world (M3). The link's `PlayerAuthRequest` keeps the order of the
table above, which is the order the login half reads.
