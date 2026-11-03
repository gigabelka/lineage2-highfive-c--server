# Game network protocol

The client side of the game half: the connection on port 7777, the protocol check, the play request to the login half, the character list
with its creation, selection and deletion, and the dispatch table with its rule for packets the server does not handle. The reference is
`ref:java/org/l2jmobius/gameserver/network/`; each class names its Java file in its header. The enter-world sequence, the restart after a death, the return to the selection and the kick from the login half are in this part as well. The rest of the
client packets come later (see [Not in this part](#not-in-this-part)).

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
  class template. The client moves to Entering and waits for the enter-world packet (see [Enter world](#enter-world)).
- **`CharacterDelete`** marks the character in a slot. With `DeleteCharAfterDays` 0 the character and its items are removed at once; otherwise
  its deletion time is set that many days ahead. The reply is `CharDeleteSuccess` and then the list again, with the first character active. A
  slot that is not in the list deletes nothing, and the list is sent all the same.

The reference refuses to delete a clan member (answer 1) and a clan leader (answer 2). The port has no clans, so it makes no such check: a
character with a clan id in a copied database is deleted like any other. The plan leaves the clan system out of scope.

## Enter world

| Direction | Opcode | Reference name | Port | State the packet is read in |
|---|---|---|---|---|
| client to server | `0x11` | `EnterWorld` | `EnterWorldPacket` | Entering |
| server to client | `0x32` | `UserInfo` | `UserInfoPacket` | |
| server to client | `0x31` | `CharInfo` | `CharInfoPacket` | |
| server to client | `0x0C` | `NpcInfo` | `NpcInfoPacket` | |
| server to client | `0x08` | `DeleteObject` | `DeleteObjectPacket` | |
| server to client | `0x2F` | `MoveToLocation` | `CreatureMoveToLocationPacket` | |
| server to client | `0x47` | `StopMove` | `CreatureStopMovePacket` | |
| server to client | `0x11` | `ItemList` | `ItemListPacket` | |
| server to client | `0xE5` | `HennaInfo` | `HennaInfoPacket` | |
| server to client | `0x5F` | `SkillList` | `SkillListPacket` | |

The opcode `0x11` names two packets, one for each direction, as in the reference: the two are in separate tables.

`EnterWorld` carries 104 bytes that the reference reads as unknown values and as five traceroute addresses. The port reads none of them. On this
packet the port loads the character: its row with the position and the current HP, MP and CP; its items (`ListItems`), the inventory and the
paperdoll in the order of their object ids; its learned skills (`ListSkills`); and the template of its class, for the base attributes, the speeds and
the collision. A class with no template, or an item the datapack does not hold, disconnects the client, and so does a failed read. The character is
placed at the point it left the world at, in the shared world (instance 0), and the state moves to `InGame`. The server then sends:

1. `UserInfo`. The port writes the base attributes, the HP, MP and CP, the paperdoll (object ids, item ids and augmentations), the walk, run and
   swimming speeds of the template, the collision, the look, the title, the class, the inventory limit and the reference's default colours. The
   values that depend on the stats come from the calculators of M5 (see [combat-and-formulas.md](combat-and-formulas.md)), and the defence counts the body alone until the worn armour of M9a: the P. Atk., P. Atk. Spd., P. Def., evasion, accuracy, critical hit, M. Atk., M. Atk. Spd.
   and M. Def. The move and attack multipliers are one, and the loads are zero until the weight is counted (M9a). The inventory limit is 80, or 100
   for a dwarf: the shipped `MaximumSlotsForNoDwarf` and `MaximumSlotsForDwarf`, which the port does not read yet.
2. `ItemList`, with every item the character owns.
3. `HennaInfo`, with the worn hennas and their bonuses (M9b).
4. `SkillList`, with the skills the character knows: for each, the passive flag as a word, the level, the id, the disabled byte and the enchant
   byte. The port has no clan, so the disabled byte is always zero. The enchant byte is one when the datapack holds an enchant level of the skill,
   which is the reference's test for the skills its window may offer to enchant. The list is the learned skills of the load plus the automatic
   ones the class tree gives at the character's level, and the temporary skill of a worn +4 item when it has one.
5. `Die`, when the character left the world with less than half a point of HP. It comes after the items, as in the reference (see
   [Death and the village](#death-and-the-village)).

The load restores the skills of `character_skills` and then teaches the automatic ones of the class tree, as the reference's `restoreSkills` and
`rewardSkills` do in that order. `AutoLearnSkills` (`Player.ini`, `False` in the shipped file) widens the reward to every skill the class tree offers,
the trainer ones included; `AutoLearnSkillsWithoutItems` is not read, because the port does not keep the item a skill learn may ask for. A skill the
datapack no longer holds is skipped at the load and is gone from the next save. The learned skills are written with the character (`SaveSkills`); the
temporary skills an item, an armour set or a penalty gives are not written, as the reference does not store them either. A learned skill is a known skill and is listed, but the port does not apply a passive skill's effects when it
is learned: some passives of a class tree, `Lucky` for one, are effects whose handlers are still stubs (M6d), and the reference applies them through the
skill's own functions. The item, armour-set and penalty passives are applied by their own paths. Learning and losing a skill
during play sends `SkillList` again: the administrative commands and the class master do, and so does the +4 skill of a worn item when its level crosses
the threshold. The reference also sends it when an armour set's skill changes; the port's `SkillList` does not hold those skills, since a set's skills
are effects on the character rather than learned skills.

The reference sends many more packets on entry (see [Not in this part](#not-in-this-part)). A real client may wait for one of them; the
real-client check will show which.

### Items

The item layer is the minimal one that enter world and creation need. M4b and M9a replace it with the full model.

- `ItemTemplates` reads the id, name, class (weapon, armour or etc item) and body part of an item from `stats/items`. It opens the file of the item's
  range of a hundred ids when the item is first asked for, and keeps it: `00100-00199.xml` holds the ids 100 to 199. An item that its file does not
  hold is not in the datapack. An integration test looks every item of the trimmed datapack up under its own id.
- `BodyPart` holds the reference's masks. `BodyParts.PaperdollSlots` gives the slots a part can be worn in: a pair of rings or earrings takes either
  slot, the right one first; a two-handed weapon takes the right hand; full armour takes the chest.
- `InitialEquipment` reads `stats/players/initialEquipment.xml`: the items each class starts with, with their count and whether they are worn.
- Character creation writes the starting items in the transaction of the row, and each item takes an object id from the allocator. A worn item goes
  to the first free slot of its body part. An item that cannot be worn in a free slot stays in the inventory; a test checks that the datapack
  gives every worn item of the nine classes a free slot, so this does not happen with the shipped data. A carried item's slot is its place in the
  inventory. Adena is not given, as the reference does not give it on creation.
- `ItemList` writes the second type of an item as the reference assigns it: a weapon 0, a shield or armour 1, jewellery 2, Adena 4, and any other
  item 5. Quest items are not told apart yet, because the quest flag is read with the quest data.
- The starting items have no elemental attribute and no enchant option, so they are written with the reference's defaults for an item without
  them: the attack element -2, the power and the defence against each element zero, and three zero enchant options.

On leaving the world the character's position, HP, MP and CP, and since M12a its level, experience, skill points and access level, are written
(`SaveState`); its items, including each item's enchant level, are written by `SaveItems`, and its learned skills by `SaveSkills`. The reference also
sets the `online` flag of the row, which the port does not write.

## Death and the village

| Direction | Opcode | Reference name | Port | State the packet is read in |
|---|---|---|---|---|
| server to client | `0x00` | `Die` | `DiePacket` | |
| server to client | `0x01` | `Revive` | `RevivePacket` | |
| server to client | `0x22` | `TeleportToLocation` | `TeleportToLocationPacket` | |
| client to server | `0x7D` | `RequestRestartPoint` | `RequestRestartPointPacket` | InGame |

- **Death.** `Creature.Die()` kills the creature and raises `Died`, and the connection of a player sends `Die` with the teleport flag set. The
  damage that kills comes with M5; until then a test calls `Die`. The reference's `Die` carries six flags after the teleport flag, for the clan
  hall, the castle, the siege headquarters, the fortress, the sweep and the fixed resurrection. The sandbox has no clan, siege or sweeper, and no
  item for the fixed resurrection, so the flags are zero.
- **The point.** `RequestRestartPoint` is answered with the village for every point type except those that need something the sandbox does not
  have: the clan hall (1), the castle (2), the siege headquarters (3), the fixed resurrection (5), an agathion (6) and the jail (27). Those are
  refused and logged. A request from a character that is alive is ignored.
- **The village.** The character is moved to the sandbox point in instance 0, and then revived. The move comes first, as `TeleportToLocation` with
  the fade flag at zero; the revive is `Revive`. The revive raises each vital to its share of the maximum when the vital is below that share, as the
  reference's `doRevive` does. The shares are `RespawnRestoreHP` (65 per cent, the default and the shipped value), `RespawnRestoreMP` and
  `RespawnRestoreCP` (zero), all read from `Player.ini`. Because the shares of MP and CP are zero, a revived character keeps those vitals.
- **Death on entry.** A character that left the world with less than half a point of HP enters dead, and the `Die` packet follows its items.

## Return to the selection

| Direction | Opcode | Reference name | Port | State the packet is read in |
|---|---|---|---|---|
| client to server | `0x57` | `RequestRestart` | `RequestRestartPacket` | InGame |
| server to client | `0x71` | `RestartResponse` | `RestartResponsePacket` | |

`RequestRestart` returns the character in the world to the character selection, as the reference does. The character leaves the world, and its
place, HP, MP and CP are written as they are when the connection closes. The server then sends `RestartResponse` with the word 1 and the
character list, with no character active. The client is authenticated again and can select a character, which enters the world as it did the
first time. The account stays in game with the login half, because the client has not left, so no logout is sent.

A request from a client that is not in the world is ignored, as the reference ignores it.

The reference refuses a restart while the character is enchanting, changing its class, trading, in combat or taking part in a festival. The port
keeps the enchanting refusal (an active enchant scroll answers 0) and has none of the other states (see [Deviations](#deviations-from-the-reference)).

## Leaving the game

| Direction | Opcode | Reference name | Port | State the packet is read in |
|---|---|---|---|---|
| client to server | `0x00` | `Logout` | `LogoutPacket` | InGame |
| server to client | `0x84` | `LeaveWorld` | `LeaveWorldPacket` | |

`Logout` is the exit button of the game window. Neither packet has a body. The server sends `LeaveWorld` as the last packet and closes the
connection once it is sent; the disconnect releases the account (the link sends `PlayerLogout`), takes the character out of the world and saves it.
An active enchant scroll refuses the request with `ActionFailed`, as the restart refuses it; the reference's other refusals (combat, trade,
olympiad), the instance exit and the offline trade are not ported.

## Administration

| Direction | Opcode | Reference name | Port | State the packet is read in |
|---|---|---|---|---|
| client to server | `0x74` | `SendBypassBuildCmd` | `SendBypassBuildCmdPacket` | InGame |
| client to server | `0x23` | `RequestBypassToServer` | `BypassToServerPacket` | InGame |
| client to server | `0x49` | `Say2` | `Say2Packet` | InGame |
| server to client | `0x19` | `NpcHtmlMessage` | `NpcHtmlMessagePacket` | |

- **The command paths.** The text after `//` arrives as `SendBypassBuildCmd`, and the command of an HTML link as `RequestBypassToServer`. Both reach the
  administrative dispatcher; the second also carries a voiced command when it starts with a dot. `Say2` carries a chat line: a line that starts with a dot
  is a voiced command, and a line that starts with `//` is read as a command. An ordinary chat line is not broadcast, because the port has no chat channels.
- **The reply.** A command answers with `NpcHtmlMessage`: a menu page, the command list or a short line. The reference uses a system message for a short
  answer; the port has no system-message packet yet, so the line is a small page.
- **The rights.** The command is checked against `config/AdminCommands.xml` and the character's level from `config/AccessLevels.xml` before the handler runs.
  See [administration.md](administration.md) for the levels, the registries and the command list.



## The kick from the login half

The login half kicks an account when a second login for it reaches the login half while the account is on a game server. The game half
receives `KickPlayer` on the link (`0x04`) and:

- releases the account, whether its client is waiting for the play check or is in the game;
- disconnects that client, which writes its character as the connection closes; and
- sends `PlayerLogout` for the account to the login half, as the reference's `sendLogout` does.

A kick for an account that this server does not hold still sends the logout. A late answer to the play check of a kicked account is ignored,
and after the kick the account can play again.

## Movement

| Direction | Opcode | Reference name | Port | State the packet is read in |
|---|---|---|---|---|
| client to server | `0x0F` | `MoveToLocation` | `MoveToLocationPacket` | InGame |
| client to server | `0x59` | `ValidatePosition` | `ValidatePositionPacket` | InGame |
| server to client | `0x79` | `ValidateLocation` | `ValidateLocationPacket` | |

- **A walk.** `MoveToLocation` carries the target, the origin the client started from, and the movement mode (the mouse or the cursor keys). The
  mode is read and not used yet. A target equal to the origin stops the character where it stands. Otherwise the character walks in a straight
  line at its walk speed (`Creature.MoveToLocation`, M3c). A target off the map is ignored, and so is any walk of a dead character.
- **The reported place.** `ValidatePosition` carries the point, the heading and the vehicle. The port takes the point through `ClientPositionCheck`,
  which is the decision of M3c. A small gap is accepted without a reply. A horizontal gap of 500 to 600 units, and a height step that the client's
  last report does not follow, are corrected: the server takes the client's point and sends `ValidateLocation` with the point it now has. A larger
  gap is taken without a reply, as the reference does not compare it. A height outside plus or minus 20000, and a point outside the map, are
  answered with the place the server has, sent as `TeleportToLocation`. The reference answers a bad height with its last server position; the port
  keeps no older place, so it sends the current one.
- The walk itself runs on the movement task of the host (M3c). These packets start the walk, stop it and check the place the client reports. The
  walk is sent to the characters that see the walker and to the walker itself, from M3e (see [visibility.md](visibility.md)).

## Clicks and targets

| Direction | Opcode | Reference name | Port | State the packet is read in |
|---|---|---|---|---|
| client to server | `0x04` | `Action` | `ActionPacket` | InGame |
| client to server | `0x48` | `RequestTargetCanceld` | `RequestTargetCanceldPacket` | InGame |
| server to client | `0x1F` | `ActionFailed` | `ActionFailedPacket` | |
| server to client | `0xB9` | `MyTargetSelected` | `MyTargetSelectedPacket` | |
| server to client | `0x23` | `TargetSelected` | `TargetSelectedPacket` | |
| server to client | `0x24` | `TargetUnselected` | `TargetUnselectedPacket` | |
| server to client | `0x18` | `StatusUpdate` | `StatusUpdatePacket` | |
| server to client | `0xB2` | `PetInfo` | `PetInfoPacket` | |
| server to client | `0x33` | `Attack` | `AttackPacket` | |
| server to client | `0x25` | `AutoAttackStart` | `AutoAttackStartPacket` | |
| server to client | `0x26` | `AutoAttackStop` | `AutoAttackStopPacket` | |

- **A click.** `Action` carries the object, the point of the click (read and not checked) and the kind of click. The object must be the character's
  target or an object the character sees in its own instance. A first click selects it; a second click on an attackable creature starts the attack
  through the character's intelligence; a shift click only selects. A click on an item on the ground walks the character to it and takes it. Every click
  is answered with `ActionFailed`, and so is a refused one.
- **A request to drop the target.** `RequestTargetCanceld` carries a short. Zero stops a cast that can still be stopped; otherwise the target is dropped,
  and the client is sent `TargetUnselected`. A target held by an effect stays.
- **The target's HP.** `StatusUpdate` carries the maximum and the current HP of a creature to the characters that have selected it. `PetInfo` shows a
  servitor to its owner; another character sees it as `SummonInfo`, which is the `NpcInfo` packet with the servitor's name (`NpcInfo` in the table above).
- **The swing.** `Attack` (`0x33`) carries the attacker, the target, the decided hit (the damage and the flags of the miss, the critical, the shield and the
  soulshot), and the points of the two creatures; it goes to the attacker and to the characters that see it when the attack starts. `AutoAttackStart`
  (`0x25`) and `AutoAttackStop` (`0x26`) name the creature and are sent once when its automatic attack starts and when the intelligence leaves the attack
  or the creature dies. The layouts and the differences are in [visibility.md](visibility.md#a-swing).

## Items on the ground

| Direction | Opcode | Reference name | Port | State the packet is read in |
|---|---|---|---|---|
| server to client | `0x05` | `SpawnItem` | `SpawnItemPacket` | |
| server to client | `0x16` | `DropItem` | `DropItemPacket` | |
| server to client | `0x17` | `GetItem` | `GetItemPacket` | |

A monster's death drops an item on the ground when `DisableMonsterDrops` is off and the automatic looting is off; the characters that see the drop are
told `DropItem` with the killer's object id, and a character that comes later is told `SpawnItem`. A click on the item walks the character to it and
takes it; the pickup is told with `GetItem`, the item leaves the world with `DeleteObject`, and the inventory is updated with `InventoryUpdate` (`0x21`,
see [items-enchant-henna.md](items-enchant-henna.md)). The item is removed after `AutoDestroyDroppedItemAfter` seconds. The settings, the layout and the
differences are in [visibility.md](visibility.md#items-on-the-ground).

## Items and the enchant

| Direction | Opcode | Reference name | Port | State the packet is read in |
|---|---|---|---|---|
| client to server | `0x19` | `UseItem` | `UseItemPacket` | InGame |
| server to client | `0x7C` | `ChooseInventoryItem` | `ChooseInventoryItemPacket` | |
| server to client | `0xE2` | `ShowCalculator` | `ShowCalculatorPacket` | |
| server to client | `0xDA` | `Dice` | `DicePacket` | |
| server to client | `0xFE 0x4A` | `ExUseSharedGroupItem` | `ExUseSharedGroupItemPacket` | |
| client to server | `0xD0 0x4C` | `RequestExTryToPutEnchantTargetItem` | `RequestExTryToPutEnchantTargetItemPacket` | InGame |
| server to client | `0xFE 0x81` | `ExPutEnchantTargetItemResult` | `ExPutEnchantTargetItemResultPacket` | |
| client to server | `0xD0 0x4D` | `RequestExTryToPutEnchantSupportItem` | `RequestExTryToPutEnchantSupportItemPacket` | InGame |
| server to client | `0xFE 0x82` | `ExPutEnchantSupportItemResult` | `ExPutEnchantSupportItemResultPacket` | |
| client to server | `0x5F` | `RequestEnchantItem` | `RequestEnchantItemPacket` | InGame |
| server to client | `0x87` | `EnchantResult` | `EnchantResultPacket` | |
| client to server | `0xD0 0x4E` | `RequestExCancelEnchantItem` | `RequestExCancelEnchantItemPacket` | InGame |
| client to server | `0xD0 0x35` | `RequestExEnchantItemAttribute` | `RequestExEnchantItemAttributePacket` | InGame |
| server to client | `0xFE 0x61` | `ExAttributeEnchantResult` | `ExAttributeEnchantResultPacket` | |
| server to client | `0xFE 0x62` | `ExChooseInventoryAttributeItem` | `ExChooseInventoryAttributeItemPacket` | |
| client to server | `0xD0 0x23` | `RequestExRemoveItemAttribute` | `RequestExRemoveItemAttributePacket` | InGame |
| server to client | `0xFE 0x74` | `ExShowBaseAttributeCancelWindow` | `ExShowBaseAttributeCancelWindowPacket` | |
| server to client | `0xFE 0x75` | `ExBaseAttributeCancelResult` | `ExBaseAttributeCancelResultPacket` | |
| server to client | `0x21` | `InventoryUpdate` | `InventoryUpdatePacket` | |

- **A use.** `UseItem` names the item by its object id and says whether the use was forced. A carried item's conditions are checked first, as the
  reference's packet checks them. A wearable item is then put on or taken off. Any other item goes to the handler its template's `handler` name gives: the
  item table holds `EnchantScrolls`, which starts the enchant, `EnchantAttribute`, which starts the attribute enchant, `ItemSkills`/`ItemSkillsTemplate`/
  `Elixir`, which apply the item's skills, `Shots`, `ExtractableItems`, which gives the products, `Calculator`, which asks the client to open the
  calculator, and `RollingDice`, which rolls and shows the die. An item whose handler the port does not have is logged and nothing else happens.
  A use of an item whose `reuse_delay` has not passed is refused before the handler with the time that is left, and the same check covers the items of its
  `shared_reuse_group`; a use that succeeds starts the delay, and the client is told the group's time with `ExUseSharedGroupItem`. The delays the
  character left the world with are told the same way when it enters again.
  The packet's own flood protector is the `UseItem` row of `FloodProtector.ini`; the dice handler adds the `RollDice` row for its own throw.
- **The four steps of an enchant** are in [items-enchant-henna.md](items-enchant-henna.md): the scroll (`UseItem`), the target and the support item
  (the two extended packets), and the attempt (`RequestEnchantItem`). The scroll's `ChooseInventoryItem` asks the client for the target.
  `RequestExCancelEnchantItem` closes a scroll enchant that the client abandoned, with the error result.
- **The attribute enchant** is three steps: `UseItem` on a stone, which makes it the active attribute item and answers with
  `ExChooseInventoryAttributeItem` (the stone's element and the highest level its kind reaches), and `RequestExEnchantItemAttribute` with the item's
  object id, or -1 for a cancel. The attempt answers with `InventoryUpdate`, `ExAttributeEnchantResult` (the power it added, whether or not the roll
  succeeded) and the character's info.
- **The inventory update.** `InventoryUpdate` carries the number of changes and, for each, its kind (one added, two modified, three removed) and the
  item in the item list's layout. The client is also sent `UserInfo` again, and on a successful enchant of a worn item the whole item list.
- **The release of an attribute** is two steps: `//releaseattribute` opens `ExShowBaseAttributeCancelWindow` with the items whose attributes may be taken
  off and the price of each, and `RequestExRemoveItemAttribute` names the item and the element. The answer is the character's info, `InventoryUpdate`, a
  line of text and `ExBaseAttributeCancelResult`. The port has no system-message packet, so the reference's message is the line of text.

## The warehouse

| Direction | Opcode | Reference name | Port | State the packet is read in |
|---|---|---|---|---|
| client to server | `0x3B` | `SendWareHouseDepositList` | `SendWareHouseDepositListPacket` | InGame |
| client to server | `0x3C` | `SendWareHouseWithDrawList` | `SendWareHouseWithDrawListPacket` | InGame |
| server to client | `0x41` | `WareHouseDepositList` | `WarehouseListPacket` | |
| server to client | `0x42` | `WareHouseWithdrawalList` | `WarehouseListPacket` | |
| client to server | `0xA7` | `RequestPackageSendableItemList` | `RequestPackageSendableItemListPacket` | InGame |
| client to server | `0xA8` | `RequestPackageSend` | `RequestPackageSendPacket` | InGame |
| server to client | `0xC8` | `PackageToList` | `PackageToListPacket` | |
| server to client | `0xD2` | `PackageSendableList` | `PackageSendableListPacket` | |

- **The window.** The reference opens the private warehouse and the freight from a warehouse keeper and a freight keeper NPC bypass; the sandbox has neither,
  so `//warehouse deposit`, `//warehouse withdraw`, `//warehouse freight` and `//warehouse package` open them (see [administration.md](administration.md)).
- **The lists.** A deposit or a withdrawal is a count, then an object id and a count for each item, twelve bytes an entry. A list that does not match the
  packet, or that names more items than the largest inventory, is ignored whole. The server's window carries the kind (one for a private warehouse or a
  freight), the character's Adena, the number of entries and, for each, the item in the item list's layout followed by its object id once more, as the
  reference writes it.
- **The package.** `PackageToList` carries the account's other characters, an object id and a name for each. `RequestPackageSendableItemList` names the
  recipient and is answered with `PackageSendableList`: the recipient, the character's Adena and the freightable items in the item list's layout, each
  followed by its object id. `RequestPackageSend` carries the recipient and a count with an object id and a count for each item, twelve bytes an entry; the
  reference accepts a zero count and the port refuses the packet, as it does for a deposit.
- **The rules** are in [items-enchant-henna.md](items-enchant-henna.md#the-warehouse-the-freight-and-the-refund): a deposit is checked whole before it
  moves items, a withdrawal checks the inventory's places and weight, and a package charges `FreightPrice` for each item and writes an offline recipient's
  freight rows at once.

## Hennas

| Direction | Opcode | Reference name | Port | State the packet is read in |
|---|---|---|---|---|
| client to server | `0xC3` | `RequestHennaItemList` | `RequestHennaItemListPacket` | InGame |
| server to client | `0xEE` | `HennaEquipList` | `HennaEquipListPacket` | |
| client to server | `0xC4` | `RequestHennaItemInfo` | `RequestHennaItemInfoPacket` | InGame |
| server to client | `0xE4` | `HennaItemDrawInfo` | `HennaItemDrawInfoPacket` | |
| client to server | `0x6F` | `RequestHennaEquip` | `RequestHennaEquipPacket` | InGame |
| client to server | `0x70` | `RequestHennaRemoveList` | `RequestHennaRemoveListPacket` | InGame |
| server to client | `0xE6` | `HennaRemoveList` | `HennaRemoveListPacket` | |
| client to server | `0x71` | `RequestHennaItemRemoveInfo` | `RequestHennaItemRemoveInfoPacket` | InGame |
| server to client | `0xE7` | `HennaItemRemoveInfo` | `HennaItemRemoveInfoPacket` | |
| client to server | `0x72` | `RequestHennaRemove` | `RequestHennaRemovePacket` | InGame |
| server to client | `0xE5` | `HennaInfo` | `HennaInfoPacket` | |

- **The window.** The reference opens it from a symbol maker NPC; the sandbox has none, so `//henna` opens it. After that the client's own packets drive it.
- **The changes.** A draw or a removal answers with `InventoryUpdate` (the dyes and the Adena), `HennaInfo`, `UserInfo` and a line.
- **The character's info.** `UserInfo` sends the calculated attributes, so a henna's change shows there; the reference does the same.

## The window requests of the world

The client asks for five things when it enters the world and opens its windows. They were found in the first client sessions
([appendix B](appendix-b-client-packets.md#observed-in-the-first-client-sessions-2026-11-04)); the code is `Clients/EnterWorldSetupPackets.cs` and
`GameClientSetup.cs`. All five are read in `InGame`. The first three below are read in `Entering` too (the client sends them right after the
character selection) and answered without a character; the cooldowns and the bag order need one, and a request for them from a client with none is
ignored.

- **`RequestManorList`** (`0xD0 0x01`) is answered with `ExSendManorList` (`0xFE 0x22`): the count and, for each of the nine castles, the id and the
  lower-cased name.
- **`RequestKeyMapping`** (`0xD0 0x21`) is answered with `ExUISetting` (`0xFE 0x70`), whose length is zero: the port stores no bindings.
- **`RequestSkillCoolTime`** (`0xA6`) is answered with `SkillCoolTime` (`0xC7`): for each skill in its reuse delay, the id, the level, the whole delay and
  the time left, both in seconds, the time left at least one.
- **`RequestAllFortressInfo`** (`0xD0 0x3D`) is answered with `ExShowFortressInfo` (`0xFE 0x15`), an empty list.
- **`RequestSaveInventoryOrder`** (`0xD0 0x24`) has no reply. It carries a count, held at 125, and that many pairs of an object id and a place. The
  place is written to each item that is in the bag.

`Creature` keeps, for the cooldown list, the skill id, its level and the delay with each reuse entry (`Creature.SkillReuse`), not only the tick it ends.

## The dispatch table

`GameClientPackets` maps the opcode byte to a row: the state the packet is allowed in, the packet's factory, and, for a few rows, a second state
(`AlsoIn`). An opcode of `0xD0` opens a
second level keyed by the `u16` that follows; it holds the three second-password packets (`0x93`, `0x94`, `0x95`), which are read in the
Authenticated state, the enchant's target and support packets (`0x4C`, `0x4D`), and the window requests of the world (`0x01`, `0x21`, `0x24`,
`0x3D`), which are read in InGame. The reference's third level, `0x51`
with an `i32` sub-id for the bookmarks, is added with the first packet that needs it.

A packet is ignored, and never answered with a disconnect, when:

- its opcode or its second-level id is not in the table, or
- it is in the table but comes in a state that does not allow it.

The ignored packet is logged once for each packet and reason (`IgnoredPacketLog`, at information level). The log is the input of the opcode
review in M13: every opcode the client sends is either implemented or listed as ignored.

## Deviations from the reference

- **The manor list and the fortress list in `Entering`.** The reference drops `RequestManorList` and `RequestAllFortressInfo` in that state; the port
  answers them, because the real client sends them there and the replies need no character.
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
- **Restart refusals.** The reference refuses a restart while the character is enchanting, changing class, trading, in combat or taking part in a
  festival, and answers 0. The port keeps the enchanting refusal, which an active scroll triggers, and has none of the other states. The reference's
  `ActionFailed` that follows the refusal is not sent, because the port has no such packet.
- **The second password.** When `config/SecondaryAuth.xml` enables it, a `CharacterSelect` before the account has answered its second password is
  not taken: the server sends the dialog instead (`Ex2ndPasswordCheck`, `0xFE 0xE5`). The three extended client packets and the three server replies,
  the storage in `account_gsdata` and the ban through the link's `TempBan` are in [hardening.md](hardening.md). The password rows are read before the
  character list is sent.
- **The kick sends no message.** The reference ends the connection of a kicked character with the system message that another person has logged in
  with the same account. The port has no system-message packet yet, so the connection closes without it.

## Not in this part

- **The adena and the shortcuts.** The reference's `initNewChar` also writes the adena, the skills the class learns at creation, and the shortcuts.
  The port writes the character row and the starting items, and a new character has no adena and no shortcuts. It has no stored skills either: its
  first entry into the world teaches it the automatic skills of its class tree (`CharacterLoader`), as every later entry does. The shortcuts wait
  for the table that holds them.
- **The other enter-world packets.** The reference's `EnterWorld` sends the shortcuts, the status of the character, friends, quests and messages too.
  The hennas (`HennaInfo`, M9b) and the skills (`SkillList`) are sent; the milestones that add the other systems send theirs.
- **The walk as others see it.** `MoveToLocation` (`0x2F`) and `StopMove` (`0x47`) to the characters that see the walker, and to the walker itself, come
  with the packets that show other characters, and M3e sends them (see [visibility.md](visibility.md)). Items on the ground are not shown yet.
- **Restore** (`CharacterRestore`, `0x7B`), and the clan checks of the deletion, which need clans (see above).
- **The other `character_*` tables.** Shortcuts and the rest are removed with a character by the milestones that fill them. The store removes
  the character row and the items it owns; the skills and the hennas are written and read, and a deletion removes them with the character.
- **The game cipher.** See [The connection](#the-connection).
