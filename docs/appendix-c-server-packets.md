# Appendix C — server packets

Every packet the game half sends. The notation is in [appendix A](appendix-a-protocol-notation.md); the classes are in
`src/L2.GameServer/Clients/` and are the authority on the exact bytes.

## Implemented

| Opcode | Reference name | Port class | Sent when |
|---|---|---|---|
| `0x2E` | `VersionCheck` | `KeyPacket` | Answer to `ProtocolVersion` |
| `0x0A` | `LoginFail` | `LoginFailPacket` | The login half refuses the play request |
| `0x09` | `CharSelectionInfo` | `CharSelectionInfoPacket` | The play request is accepted, and after a deletion or a return to the selection |
| `0x0D` | `NewCharacterSuccess` | `NewCharacterSuccessPacket` | `NewCharacter` |
| `0x0B` | `CharSelected` | `CharacterSelectedPacket` | `CharacterSelect` is accepted |
| `0x73` | `SSQInfo` | `SsqInfoPacket` | Before `CharSelected` |
| `0x0F` | `CharCreateOk` | `CharCreateOkPacket` | Creation accepted |
| `0x10` | `CharCreateFail` | `CharCreateFailPacket` | Creation refused |
| `0x1D` | `CharDeleteSuccess` | `CharDeleteSuccessPacket` | Deletion accepted |
| `0x20` | `ServerClose` | `ServerClosePacket` | A banned character is selected |
| `0x71` | `RestartResponse` | `RestartResponsePacket` | `RequestRestart` |
| `0x32` | `UserInfo` | `UserInfoPacket` | Enter world; an administrative or voiced change |
| `0x11` | `ItemList` | `ItemListPacket` | Enter world; an item change |
| `0x00` | `Die` | `DiePacket` | The character dies, or enters dead |
| `0x01` | `Revive` | `RevivePacket` | The village restart |
| `0x22` | `TeleportToLocation` | `TeleportToLocationPacket` | The village restart; a refused position |
| `0x79` | `ValidateLocation` | `ValidateLocationPacket` | The reported place is corrected |
| `0x19` | `NpcHtmlMessage` | `NpcHtmlMessagePacket` | An administrative command's page or line |

## Extended

| Id | Reference name | Port class | Sent when |
|---|---|---|---|
| `0xFE 0xE5` | `Ex2ndPasswordCheck` | `Ex2ndPasswordCheckPacket` | The second-password dialog or its OK |
| `0xFE 0xE6` | `Ex2ndPasswordVerify` | `Ex2ndPasswordVerifyPacket` | The answer to an attempt, and the ban |
| `0xFE 0xE7` | `Ex2ndPasswordAck` | `Ex2ndPasswordAckPacket` | The answer to a save or a change |
| `0xFE 0x4A` | `ExUseSharedGroupItem` | `ExUseSharedGroupItemPacket` | A use of an item with a shared reuse group, a refusal by its delay, and enter world |

The three second-password packets are described in [hardening.md](hardening.md#second-password), with the client's side.

## Layouts

The fields are in the order the class writes them. A trailing `...` means the port writes the reference's fixed tail of zero fields; the class has
every field and its comment.

- **`KeyPacket`** — `u8 0x2E`, `u8 accepted`, `key[8]`, `i32 0` (the encryption flag), `i32 serverId`, `u8 1`, `i32 0`.
- **`LoginFailPacket`** — `u8 0x0A`, `i32 reason` (1 = system error, try later).
- **`CharSelectionInfoPacket`** — `u8 0x09`, `i32 count`, `i32 maxCharacters`, `u8 0`, then for each character: the name, the object id, the account,
  the play session id, the clan id, `i32 0`, the sex, the race, the base class, `i32 1`, the position, the current HP and MP (`f64`), the SP, the
  experience (`i64`), the progress to the next level (`f64`), the level, the karma, the PK and PvP counts, seven zero words, the 26 paperdoll item
  ids in `Paperdoll.ReadOrder`, the hair, the maximum HP and MP (`f64`), the deletion timer (seconds, -1 for a ban), the class, the active flag, the
  weapon's enchant level, `...`.
- **`NewCharacterSuccessPacket`** — `u8 0x0D`, `i32 count`, then for each of the nine classes: `i32 race`, `i32 classId`, and for each of the six
  attributes `i32 0x46`, `i32 value`, `i32 0x0A`.
- **`CharacterSelectedPacket`** — `u8 0x0B`, the name, the object id, the title, the session id, the clan id, `i32 0`, the sex, the race, the class,
  `i32 1`, the position, the current HP and MP (`f64`), the SP, the experience (`i64`), the level, the karma, the PK count, the six attributes, the
  in-game minute, `...` up to the reference's 64-byte tail.
- **`SsqInfoPacket`** — `u8 0x73`, `i16 256`. The port has no seven signs, so the state is constant.
- **`CharCreateOkPacket`** — `u8 0x0F`, `i32 1`.
- **`CharCreateFailPacket`** — `u8 0x10`, `i32 reason` (the reference's creation reasons: 0, 1, 2, 3, 4).
- **`CharDeleteSuccessPacket`** — `u8 0x1D`.
- **`ServerClosePacket`** — `u8 0x20`.
- **`RestartResponsePacket`** — `u8 0x71`, `i32 accepted`.
- **`UserInfoPacket`** — `u8 0x32`, the position, `i32 0` (no vehicle), the object id, the name, the race, the sex, the base class, the level, the
  experience (`i64`), the progress (`f64`), the six attributes, the maximum and current HP, the maximum and current MP, the SP, the load and its
  limit, the inventory limit, the paperdoll three times (object ids, item ids, augmentations), the talisman and cloak words, the ten combat values
  (P. Atk., P. Atk. Spd., P. Def., evasion, accuracy, critical, M. Atk., M. Atk. Spd., P. Atk. Spd. again, M. Def.), the PvP flag, the karma, the
  four speeds and four flying speeds, the two multipliers (`f64`), the collision radius and height (`f64`), the hair and face, the builder level, the
  title, the clan and ally words, the mount and store types, the PK and PvP counts, `...` through the vitals, vitality, name colour and title
  colour to the attack element and its six defences. The ten combat values come from the calculators of M5.
- **`ItemListPacket`** — `u8 0x11`, `i16 showWindow`, `i16 count`, then for each item: the object id, the item id, the slot, the count (`i64`), the
  second type, the custom type 1, the worn flag, the body part, the enchant level, the custom type 2, the augmentation, the mana (-1), the time
  (-9999), the attack element (-2), its power, the six element defences and three zero enchant options; finally `i16 0` (no inventory block).
- **`DiePacket`** — `u8 0x00`, the object id, `i32 canTeleport`, the six reference flags (clan hall, castle, headquarters, fortress, sweep, fixed
  resurrection), all zero, and `i32 0`.
- **`RevivePacket`** — `u8 0x01`, the object id.
- **`TeleportToLocationPacket`** — `u8 0x22`, the object id, the position, the heading and `i32 0` (no fade).
- **`ValidateLocationPacket`** — `u8 0x79`, the object id, the position and the heading.
- **`NpcHtmlMessagePacket`** — `u8 0x19`, `i32 npcObjectId` (0 for an administrative page), the HTML as a `string`, `i32 itemId` (0).
- **`InventoryUpdatePacket`** — `u8 0x21`, `i16` the number of changes, and for each a `i16` kind (one added, two modified, three removed) and the item
  in the item list's layout.
- **`ChooseInventoryItemPacket`** — `u8 0x7C`, `i32` the scroll's item id.
- **`EnchantResultPacket`** — `u8 0x87`, `i32` the result code, `i32` the crystal id and `i64` the count (both zero in the port).
- **`ExPutEnchantTargetItemResultPacket`** / **`ExPutEnchantSupportItemResultPacket`** — `u8 0xFE`, `u16 0x81`/`0x82`, `i32` the item's object id or zero.
- **`ExUseSharedGroupItemPacket`** — `u8 0xFE`, `u16 0x4A`, `i32` the item id, `i32` the shared group, `i32` the seconds left and `i32` the delay in seconds.
- **`HennaInfoPacket`** — `u8 0xE5`, six `u8` bonuses (INT, STR, CON, MEN, DEX, WIT), `i32 3` slots, `i32` the worn count and, for each, the dye id and
  `i32 1`.
- **`HennaItemDrawInfoPacket`** — `u8 0xE4`, the dye id, the dye item id, `i64` the dye count and the fee, the class flag, `i64` the Adena, and the six
  attributes as `i32` now and `u8` with the henna.
- **`HennaEquipListPacket`** — `u8 0xEE`, `i64` the Adena, `i32 3` slots, `i32` the count and, for each henna, the dye id, the dye item id, `i64` the
  dye count and the fee, and the class flag.
- **`HennaRemoveListPacket`** — `u8 0xE6`, `i64` the Adena, `i32 0`, `i32` the worn count and, for each, the dye id, the dye item id, the returned
  count, `i32 0`, the fee, `i32 0` and `i32 1`.
- **`HennaItemRemoveInfoPacket`** — `u8 0xE7`, the same fields as the draw's information, with the attributes without the henna and the removal's
  count and fee.

## What the port does not send

The reference's enter-world sequence is longer: skills and their reuse, shortcuts, subclasses, the friends and quest lists, the macro list,
the status update, the party and clan windows, the buffers of the characters and NPCs around the player, and the system messages. The milestones
that add those systems add their packets; [game-network-protocol.md](game-network-protocol.md#not-in-this-part) lists the state. The login half's
packets are in [login-server.md](login-server.md), and the link's in [interserver-protocol.md](interserver-protocol.md).
