# Appendix B — client packets

Every opcode the game half reads, and the families it knowingly ignores. The notation is in [appendix A](appendix-a-protocol-notation.md). The
implementation is `src/L2.GameServer/Clients/GameClientPackets.cs` and the packets it names.

## Implemented

| Opcode | Reference name | Port class | State |
|---|---|---|---|
| `0x0E` | `ProtocolVersion` | `ProtocolVersionPacket` | Connected |
| `0x2B` | `AuthLogin` | `AuthLoginPacket` | Connected |
| `0x13` | `NewCharacter` | `NewCharacterPacket` | Authenticated |
| `0x0C` | `CharacterCreate` | `CharacterCreatePacket` | Authenticated |
| `0x12` | `CharacterSelect` | `CharacterSelectPacket` | Authenticated |
| `0x0D` | `CharacterDelete` | `CharacterDeletePacket` | Authenticated |
| `0x11` | `EnterWorld` | `EnterWorldPacket` | Entering |
| `0x57` | `RequestRestart` | `RequestRestartPacket` | InGame |
| `0x7D` | `RequestRestartPoint` | `RequestRestartPointPacket` | InGame |
| `0x0F` | `MoveToLocation` | `MoveToLocationPacket` | InGame |
| `0x59` | `ValidatePosition` | `ValidatePositionPacket` | InGame |
| `0x74` | `SendBypassBuildCmd` | `SendBypassBuildCmdPacket` | InGame |
| `0x23` | `RequestBypassToServer` | `BypassToServerPacket` | InGame |
| `0x49` | `Say2` | `Say2Packet` | InGame |

## Extended

| Id | Reference name | Port class | State |
|---|---|---|---|
| `0xD0 0x93` | `RequestEx2ndPasswordCheck` | `RequestEx2ndPasswordCheckPacket` | Authenticated |
| `0xD0 0x94` | `RequestEx2ndPasswordVerify` | `RequestEx2ndPasswordVerifyPacket` | Authenticated |
| `0xD0 0x95` | `RequestEx2ndPasswordReq` | `RequestEx2ndPasswordReqPacket` | Authenticated |

The three second-password packets are the only extended client packets the port reads. The reference's second level has about 300 entries; the rest
belong to the subsystems below.

## What each one does

- **`ProtocolVersion`** — records the revision, answers the key packet, closes a refused revision or a `-2` ping. The accepted revisions are
  `267;268;271;273` from `GameServer.ini`.
- **`AuthLogin`** — lower-cases the account, sends the play check over the link with the four keys, and accepts the client when the login half
  answers. Two logins on one account of this server are refused.
- **`NewCharacter`** — answers the nine starting classes (`NewCharacterSuccess`).
- **`CharacterCreate`, `CharacterDelete`, `CharacterSelect`** — the selection screen. Creation runs the reference's checks in its order; deletion
  marks or removes the row; selection passes the flood protector and the second password before it enters `Entering`.
- **`EnterWorld`** — loads the character with its items, places it where it left, sends `UserInfo` and `ItemList`, and sends `Die` when it entered
  dead. The reference's 104-byte body is not read.
- **`RequestRestart`, `RequestRestartPoint`** — the return to the selection and the village restart after a death.
- **`MoveToLocation`, `ValidatePosition`** — the walk and the reported place. The walk is a straight line with no geodata; the position check is
  `ClientPositionCheck`.
- **`SendBypassBuildCmd`, `RequestBypassToServer`, `Say2`** — the administrative and voiced command paths. An ordinary chat line is not broadcast:
  the port has no chat channels.

## Knowingly ignored

These are the reference's opcode families that a High Five client sends and the port ignores, each because its subsystem is out of scope. They are
the entries of `ref:java/.../network/ClientPackets.java` and `ExClientPackets.java` minus the implemented rows; the port cannot enumerate them one
by one until a client session has shown which the client really sends, and that session has not been run.

| Family | Examples of the reference's names | Why |
|---|---|---|
| Attack and target | `AttackRequest`, `Action`, `RequestTargetCanceld` | `Action` and `RequestTargetCanceld` are ported: a click selects, a second click on a monster starts the attack through the character's intelligence, and a request drops the target (see [visibility.md](visibility.md)). `AttackRequest` is not, because the second click does its work. |
| Item use and drop | `RequestDropItem`, `RequestUnEquipItem` | The client's `UseItem` is ported (M9b); dropping and unequipping on their own are not. The bridge's `EquipItem` is the port's other equip path. |
| Social and shortcuts | `RequestSocialAction`, `RequestShortCutReg`, `RequestShortCutUse` | Not ported. |
| Party, friends and clan | `RequestJoinParty`, `RequestAnswerJoinParty`, `RequestFriendInvite`, `RequestClanAskJoinByName` | M6b is the server-side party; its packets, and the social systems, are not ported. |
| Trade, warehouse, private store | `RequestTrade`, `RequestWarehouseDeposit`, `RequestPrivateStoreBuy` | M9b; no service NPCs. |
| Shops and multisell | `RequestBuyItem`, `RequestSellItem`, `MultiSellChoose` | No `buylists/` or `multisell/` in the trim. |
| Quests, macros | `RequestQuestList`, `RequestShowMiniMap`, `RequestMakeMacro` | Dropped with the quests and the macro data. |
| Enchanting and hennas | `RequestExEnchantSkill`, `RequestExCancelEnchantItem` | The item enchant and the henna packets are ported (M9b); the skill enchant and the cancel are not. |
| Pets, servitors, summoning | `RequestPetUseItem`, `RequestDismissServitor` | M10a is the server-side servitor; its client packets are not ported, and M10b is deferred. |
| Seven signs, Olympiad, duels, observers, community board | `RequestSevenSignsInfo`, `RequestOlympiadMatchList`, `RequestDuelStart`, `RequestJoinPartyRoom` | Optional or dropped milestones (O1, O2). |
| Crates, fishing, airships, doors and the rest | `RequestOpenCrate`, `RequestFishingSkillList`, `RequestExGetOnAirShip` | Dropped with the content they read. |

The client also sends a handful of setup packets on entering the world. The port answers the five that the sessions below showed
(`RequestKeyMapping`, `RequestManorList`, `RequestSkillCoolTime`, `RequestAllFortressInfo` and `RequestSaveInventoryOrder`) and ignores the rest
(the item-aura and tutorial messages), logging each once.

### Observed in the first client sessions (2026-11-04)

A real client logged in, entered the world and stayed a short while, three times. The log named five packets that the dispatch table did not hold,
all five in the reference's tables. The port now answers each one in the state `InGame`. A third session showed that the client sends
`RequestManorList`, `RequestKeyMapping` and `RequestAllFortressInfo` earlier, right after the character selection and before the enter-world packet,
while the client is in `Entering` and has no character yet. The port answers those three in `Entering` too, because their replies do not depend on the
character. The reference answers only `RequestKeyMapping` there and drops the other two silently; answering them is a harmless difference.

| Packet | Reference name | The port's answer |
|---|---|---|
| `0xD0 0x0001` | `RequestManorList` | `ExSendManorList` (`0xFE 0x22`): the nine castles of the map, with their lower-cased names. The port has no castles; the window opens. |
| `0xD0 0x0021` | `RequestKeyMapping` | `ExUISetting` (`0xFE 0x70`) with a zero length: no bindings are stored, so the client keeps its own. The reference's `StoreCharUiSettings` switch (`Player.ini`, default `True`) is not read: the port always answers. |
| `0xA6` | `RequestSkillCoolTime` | `SkillCoolTime` (`0xC7`): the skills that are still in their reuse delay, from `Creature.ActiveSkillReuses`. The delays are not saved across a relog, so the list at enter world is empty. |
| `0xD0 0x0024` | `RequestSaveInventoryOrder` | No reply. `PlayerInventory.ApplyBagOrder` sets the place of each item in the bag (at most 125 entries, as the client's limit); a worn item or an unknown id is skipped. The place is the item's `loc_data` and is saved with it. |
| `0xD0 0x003D` | `RequestAllFortressInfo` | `ExShowFortressInfo` (`0xFE 0x15`) with an empty list: no fortresses. |

## The review

Since M13 the client host logs, at shutdown, every packet and reason the port ignored during the run:

```
Opcode review: <count> client packets were ignored during this run.
Opcode review: 0xD0 0x0002 — unknown.
Opcode review: 0x1B — sent in the InGame state.
```

The entry is recorded once per packet and reason, whether or not `DebugUnknownPackets` prints the line. A session against this build replaces the
reasoning above with the observed list; until then the plan's exit check for M13 remains open (see [hardening.md](hardening.md#opcode-coverage)).
