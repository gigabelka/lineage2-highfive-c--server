# Game network protocol

The client side of the game half, first part: the connection on port 7777, the protocol check, the play request to the login half,
and the dispatch table with its rule for packets the server does not handle. The reference is `ref:java/org/l2jmobius/gameserver/network/`;
each class names its Java file in its header. The character list, enter world and the rest of the client packets come later
(see [Not in this part](#not-in-this-part)).

## The connection

The listener binds `GameserverHostname:GameserverPort` (`0.0.0.0:7777` in the shipped file). It is the last hosted service the game half
registers, as in the reference: the world and the link to the login half start first. A failure to bind stops the host with exit code 1.

The server sends nothing when a client connects. The client's first packet is `ProtocolVersion`.

Packets are not encrypted. `PacketEncryption` must be `False`; the host refuses to start with `True`, because the game cipher is not
wired in this build. The key packet still carries eight key bytes, as the reference's does.

## Handshake

| Direction | Opcode | Reference name | Port | State the packet is read in |
|---|---|---|---|---|
| client to server | `0x0E` | `ProtocolVersion` | `ProtocolVersionPacket` | Connected |
| server to client | `0x2E` | `VersionCheck` (the key packet) | `KeyPacket` | |
| client to server | `0x2B` | `AuthLogin` | `AuthLoginPacket` | Connected |
| server to client | `0x0A` | `LoginFail` | `LoginFailPacket` | |

`ProtocolVersion` carries an `i32` revision. The server answers with the key packet. Its body is:

| Offset | Size | Value |
|---|---|---|
| 0 | 1 | the opcode `0x2E` |
| 1 | 1 | the result: 1 when the revision is in `AllowedProtocolRevisions`, 0 when it is not |
| 2 | 8 | the key bytes, random per connection |
| 10 | 4 | the encryption flag, always 0 here |
| 14 | 4 | the server id the link holds: the id the login half assigned, or the requested id until it has answered |
| 18 | 1 | 1 |
| 19 | 4 | 0 |

A refused revision gets result 0, and the connection closes after that packet. The revision `-2` is a ping from a newer client build;
the connection closes without a reply, as in the reference. A `ProtocolVersion` that is too short for its value counts as revision 0.
The key bytes are drawn per connection from `RandomNumberGenerator`.

`AuthLogin` is refused until the protocol check has passed: a client that sends it earlier is disconnected. A second `AuthLogin` on the same
connection is ignored.

## Play request

The client's `AuthLogin` carries the login as a UTF-16LE string with a terminator, then four `i32` values in this order: the second play key,
the first play key, and the two login keys. The port reads them in that order.

1. The login is lower-cased. An empty login disconnects the client.
2. The account is checked against the accounts this server holds. An account that is already waiting or in game is refused: the connection is
   closed and the login half is not asked. This is the reference's `addGameServerLogin`.
3. The link sends `PlayerAuthRequest` with the account and the four keys in the order `PlayOk1`, `PlayOk2`, `LoginOk1`, `LoginOk2`. While the
   link is down the request cannot be sent, and the client is disconnected.
4. The login half answers with `PlayerAuthResponse`:
   - **accepted:** the account is marked as in game, the link sends `PlayerInGame` for it, and the client moves to Authenticated.
   - **refused:** the client receives `LoginFail` with reason 1, the connection closes, and the link sends `PlayerLogout`.
5. When a client's connection closes, in any state, the account it held is released and the link sends `PlayerLogout`. The client is found by
   its connection, not by its account name, so a connection that drops before the name is set is still released.

An answer for an account that is not waiting is ignored.

## The dispatch table

`GameClientPackets` maps the opcode byte to a row: the state the packet is allowed in, and the packet's factory. An opcode of `0xD0` opens a
second level keyed by the `u16` that follows; that level is empty for now. The reference's third level, `0x51` with an `i32` sub-id for the
bookmarks, is added with the first packet that needs it.

A packet is ignored, and never answered with a disconnect, when:

- its opcode or its second-level id is not in the table, or
- it is in the table but comes in a state that does not allow it.

The ignored packet is logged once for each packet and reason (`IgnoredPacketLog`, at information level). The log is the input of the opcode
review in M13: every opcode the client sends is either implemented or listed as ignored.

## Deviations from the reference

- **The play check without a link.** The reference queues the request while the link is down, which sends nothing, and the client waits.
  The port disconnects the client, so the client does not wait for an answer that cannot come.
- **One table for the accounts.** The reference keeps the waiting clients and the clients in game in two structures and removes a waiting
  client on disconnect. The port keeps both states in one table under one lock, so a disconnect and an answer cannot race into two
  different messages to the login half.
- **Encryption refused.** The reference supports `PacketEncryption = True`. The port stops at start-up with that value, until the game cipher
  is wired into the client connection.

## Not in this part

- **The character list.** After an accepted play request the reference sends `CharSelectionInfo` (opcode `0x09`). It needs the characters
  and the datapack's experience table, so it comes with the next part of M3d. Until then an accepted client waits at that point.
- **The login half's kick.** `KickRequested` is not subscribed. The reference's kick stores and deletes the player of the account, which needs
  the `Player` object, so the kick comes with M3d's player part. The login half's request is dropped until then.
- **The states Entering and In game.** The port has the two states the handshake needs, Connected and Authenticated.
- **Outbound `0xFE` packets.** The reference's extended server packets are not written yet.
- **The game cipher.** See [The connection](#the-connection).
