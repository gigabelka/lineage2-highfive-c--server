# Game network protocol

The client side of the game half: the connection on port 7777, the protocol check, the play request to the login half, the character list
with its creation, selection and deletion, and the dispatch table with its rule for packets the server does not handle. The reference is
`ref:java/org/l2jmobius/gameserver/network/`; each class names its Java file in its header. Enter world and the rest of the client packets
come later (see [Not in this part](#not-in-this-part)).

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
   - **accepted:** the account is marked as in game, the link sends `PlayerInGame` for it, the client moves to Authenticated, and it is sent
     its character list (see [The character list](#the-character-list)).
   - **refused:** the client receives `LoginFail` with reason 1, the connection closes, and the link sends `PlayerLogout`.
5. When a client's connection closes, in any state, the account it held is released and the link sends `PlayerLogout`. The client is found by
   its connection, not by its account name, so a connection that drops before the name is set is still released.

An answer for an account that is not waiting is ignored.

## The character list

After an accepted play request the port reads the account's characters on a worker thread and sends `CharSelectionInfo` (opcode `0x09`).
The read blocks on the database, so it does not run under the lock of the account table. The list holds, for each character and in creation
order:

- the name, the object id, the account name and the play session id (the first play key);
- the clan, the sex, the race, the base class, the position, the current and maximum HP and MP;
- the SP, the experience as an `i64`, and the share of the way to the next level, computed in single precision as the reference does;
- the level, the karma, the PK and PvP kills, and the paperdoll: 26 item ids in the reference's read order (`Paperdoll.ReadOrder`);
- the hair style, the hair colour and the face, the deletion timer, the active class, the weapon's enchant level and the vitality.

The deletion timer is the seconds left until the character is removed, 0 when no deletion is pending, and -1 for a banned character (an access
level below 0). The active character is the one that logged in last; the first one wins a tie, and no character is active when none logged in.

A character whose deletion time has passed is removed while the list is read, as the reference does. A failed read disconnects the client
instead of showing it an empty list (see [Deviations](#deviations-from-the-reference)).

## Creation screen, selection and deletion

| Direction | Opcode | Reference name | Port | State the packet is read in |
|---|---|---|---|---|
| client to server | `0x13` | `NewCharacter` | `NewCharacterPacket` | Authenticated |
| server to client | `0x0D` | `NewCharacterSuccess` | `NewCharacterSuccessPacket` | |
| client to server | `0x12` | `CharacterSelect` | `CharacterSelectPacket` | Authenticated |
| server to client | `0x73` | `SSQInfo` | `SsqInfoPacket` | |
| server to client | `0x0B` | `CharSelected` | `CharacterSelectedPacket` | |
| client to server | `0x0C` | `CharacterCreate` | `CharacterCreatePacket` | Authenticated |
| client to server | `0x0D` | `CharacterDelete` | `CharacterDeletePacket` | Authenticated |
| server to client | `0x1D` | `CharDeleteSuccess` | `CharDeleteSuccessPacket` | |
| server to client | `0x0F` | `CharCreateOk` | `CharCreateOkPacket` | |
| server to client | `0x10` | `CharCreateFail` | `CharCreateFailPacket` | |
| server to client | `0x20` | `ServerClose` | `ServerClosePacket` | |

- **`NewCharacter`** asks for the creation screen. The reply lists the nine starting classes in the reference's order (0, 10, 18, 25, 31, 38,
  44, 49, 53), each with its race, its class id and its six base attributes. The two Kamael classes of the reference are not offered.
- **`CharacterCreate`** carries a name and twelve words: the race, which is ignored, the sex, the class, six attributes that are ignored, and
  the hair style, the hair colour and the face. The checks run in the reference's order, and the first that fails gives the reason the client
  is shown in `CharCreateFail`: the name length (3), the forbidden words and the name rules (4), the account's limit (1), the name already in
  use (2), and anything else, such as a class that is not one of the nine starting classes, a race the configuration does not allow, or an
  appearance out of range (0). The name rules are `CnameTemplate` on the whole name and letters or digits only. The count, the name and the
  insert run under one lock, so two creations cannot take one name. A created character starts at the sandbox point, with full HP and MP:
  the level-up gain of its class at level 1, multiplied by the bonus of CON (HP and CP) or MEN (MP), rounded down, as the reference's
  `FuncMaxHpMul`, `FuncMaxCpMul` and `FuncMaxMpMul` do. Its vitality is `StartingVitalityPoints`, and its title is `StartingTitle`.
  The reply is `CharCreateOk` with the word 1. The list is read again so that the new character has its slot, and it is not sent, as the
  reference does not send it.
- **`CharacterSelect`** names a character by its slot, which is an index into the list the client was last sent. An empty slot is ignored. A
  banned character gets `ServerClose` and the connection closes. Otherwise the client receives `SSQInfo` with state 0 (the port has no seven
  seals) and `CharSelected` with the name, the title, the look, the position, the vitals, the in-game minute and the base attributes of the
  class template. The client moves to Entering and waits for the enter-world packet, which is not ported yet.
- **`CharacterDelete`** marks the character in a slot. With `DeleteCharAfterDays` 0 the character and its items are removed at once; otherwise
  its deletion time is set that many days ahead. The reply is `CharDeleteSuccess` and then the list again, with the first character active. A
  slot that is not in the list deletes nothing, and the list is sent all the same.

The reference refuses to delete a clan member (answer 1) and a clan leader (answer 2). The port has no clans, so it makes no such check: a
character with a clan id in a copied database is deleted like any other. The plan leaves the clan system out of scope.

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
- **A failed read of the characters disconnects.** The reference's loader catches the exception, logs it, and shows the client the characters
  it could read, which may be none. The port disconnects, so a client does not take a database error for an account with no characters.
- **The paperdoll order keeps a duplicate.** The reference's order lists the right hand at two positions. The port keeps the array as it is,
  so the packet has the reference's shape.
- **The augmentation is always 0.** The augmentation tables are not in the trimmed datapack, so the list writes 0 where the reference writes the
  weapon's augmentation id.
- **A failed write answers the client.** The reference's `Player.create` returns null when the insert fails, and the handler then reads the null
  and throws, so the client gets no answer. The port refuses with `CreationFailed` and logs the error. A failed read of the account's characters
  or of the name is refused the same way.
- **An empty `ForbiddenNames` refuses nothing.** The reference splits an empty value into one empty word, and every name contains the empty
  word, so with an empty list it refuses every name. The port drops empty words. This is read from the reference's `String.split` and
  `contains`, and was not run against the reference.
- **No fake-player names.** The reference refuses a name that belongs to one of its fake players. The port has no fake players, so it makes
  no such check.

## Not in this part

- **The starting equipment, adena, skills and shortcuts.** The reference's `initNewChar` also writes the class's initial equipment, the adena,
  the skills the class learns at creation, and the shortcuts. The port writes the character row only, so a new character has no items and no
  shortcuts yet. The equipment comes with the minimal item layer of M3d (`initialEquipment` and the item templates it names), the skills with
  M6, and the shortcuts with the table that holds them.
- **Enter world** (`EnterWorld`, `0x11`), the `InGame` state, and the packets a character needs on entry. The character is not loaded into the
  world yet; the state after selection is Entering.
- **Restore** (`CharacterRestore`, `0x7B`), and the clan checks of the deletion, which need clans (see above).
- **The login half's kick.** `KickRequested` is not subscribed. The reference's kick stores and deletes the player of the account, which needs
  the `Player` object, so the kick comes with the player part of M3d. The login half's request is dropped until then.
- **The other `character_*` tables.** Skills, shortcuts, hennas and the rest are removed with a character by the milestones that fill them.
  The store removes the character row and the items it owns.
- **Outbound `0xFE` packets.** The reference's extended server packets are not written yet.
- **The game cipher.** See [The connection](#the-connection).
