# Visibility

Visibility decides what a character's client knows about the other objects: which characters, monsters, servitors and ground items it is shown, when they
are removed, how their walks reach it, and which target it has selected and what HP the target has. This page covers milestone M3e: the packets that show a
character, an NPC, a servitor or an item on the ground, the packet that removes one, the walk and its stop, the target packets, the status update of a
target, the pickup of an item, and the swing with the automatic attack it starts. The reference is
`ref:java/org/l2jmobius/gameserver/entity/World.java` (the region switch and the visible-object queries),
`ref:java/org/l2jmobius/gameserver/entity/actor/Creature.java` (`stopMove`, `broadcastStatusUpdate`), `ref:java/org/l2jmobius/gameserver/entity/actor/Player.java`
(`setTarget`, `doPickupItem`), `ref:java/org/l2jmobius/gameserver/entity/actor/Summon.java` (`broadcastNpcInfo`, `sendInfo`),
`ref:java/org/l2jmobius/gameserver/entity/actor/Npc.java` (`dropItem`), `ref:java/org/l2jmobius/gameserver/entity/item/instance/Item.java` (`dropMe`,
`pickupMe`, `sendInfo`), the click handler `ref:dist/game/data/scripts/handlers/actions/click/NpcClick.java` and `ItemClick.java`, the drop path of
`ref:java/org/l2jmobius/gameserver/entity/actor/Attackable.java` (`doItemDrop`), and the packet writers and readers under `network/serverpackets/` and
`network/clientpackets/`. Their layouts are the MIT ones.

## The rule

An object is seen by every character that stands in the 27 regions around it, in its instance. The regions decide it, not a radius, as in the reference.
`WorldVisibility.VisibleFrom` collects the spawned objects of those 27 regions that share the object's instance id, except the object itself. Visibility
is not stored per object, so there is no list of known objects to keep in step with the world.

Seven events send packets, and each one is an exchange between an object and the objects around it:

- **A spawn.** The characters around the object are shown it, and the object is shown them. A character that enters the world is shown everything that
  stands near it at that moment. A servitor is shown to its owner as a pet and to the other characters as a summon. An item on the ground is shown as a
  drop (`DropItem`, with the creature that dropped it) while it is being spawned, and as a plain item (`SpawnItem`) to a character that comes later.
- **A change of region or of instance.** The objects seen before the change and not after are forgotten; the objects seen after and not before are shown.
  The exchange runs in both directions, so a character is told about the objects that left its view and about its own change of view.
- **A decay.** The characters that saw the object forget it. The object's own client is not told, because it leaves the world as well. An item that its
  time removes, and an item that is picked up, leave this way.
- **A walk and a stop.** A walk sends `MoveToLocation` to the characters that see the walker, and to the walker itself. A stop sends `StopMove` to the same
  characters. `Creature.StopMove` always sends it, as the reference's `stopMove` does. The walker is told too because the reference's broadcast reaches
  the player it is sent from (`Player.broadcastPacket` sends the packet to the player first). A walk that a client asks for is therefore echoed to it,
  and a walk the server starts for a character, such as one made by its attack, reaches its client.
- **A selection and a change of HP.** The character that selects a creature is shown the selection, the creature's position is corrected, and the HP of
  the creature is sent. The characters that see the selector are shown the selection. A change of the HP of a creature is sent to the characters that
  have selected it, and to no one else. Clearing a target is shown to the character and to the characters that see it.
- **A pickup.** The character that takes an item from the ground and the characters that see it are shown `GetItem` with the character and the item's
  point, and then the item leaves the view as any decaying object does.
- **A swing.** The attacker and the characters that see it are shown `Attack` as soon as the attack starts, with the hit the attack has already decided:
  the target, the damage, the flags of the miss, the critical, the shield and the soulshot, and the points of the two creatures. The first blow that
  lands, and the character a blow is aimed at even when it misses, start the automatic attack: `AutoAttackStart` goes to the creature's own client and to
  the characters that see it. Leaving the attack intention, and a death, send `AutoAttackStop` once. The reference's stance task sends a further stop 15
  seconds after a character's last attack; the port sends the stop when the intelligence leaves the attack instead.

A teleport changes the instance and then the position, so it runs two exchanges. The client sees the intermediate view as well, which is a few more
packets than one exchange would send.

## The packets

All of them are `ViewPacket`s: their payload does not depend on the client, so `Payload()` gives the bytes that a test checks without a connection.

| Packet | Opcode | Class | Content |
|---|---|---|---|
| `CharInfo` | `0x31` | `CharInfoPacket` | The position, the object id, the name, the race, the sex, the base class, the paperdoll item ids and augmentations, the walk and run speeds, the hair, the title, the clan id and the states, then the trailing block the reference writes. |
| `NpcInfo` | `0x0C` | `NpcInfoPacket` | The template id plus 1000000, the attackable flag, the position, the speeds, the collision radius and height (from the template), no weapons, the state flags, an empty name and an empty title, then the trailing block. |
| `SummonInfo` (the `NPC_INFO` layout) | `0x0C` | `SummonInfoPacket` | A servitor as another character sees it: the same layout as `NpcInfo`, with the servitor's name and its owner's name as the title, and the attackable flag zero. |
| `PetInfo` | `0xB2` | `PetInfoPacket` | A servitor as its owner sees it: the summon type (one for a servitor), the stats the client shows, the HP and the MP, the level, the time the servitor has left and its whole time, the owner's name as the title. |
| `DeleteObject` | `0x08` | `DeleteObjectPacket` | The object id, then a one: the object disappears, it does not dismount. |
| `MoveToLocation` | `0x2F` | `CreatureMoveToLocationPacket` | The object id, the destination, then the origin. The origin is taken when the packet is made, so a later step of the walk does not change it. |
| `StopMove` | `0x47` | `CreatureStopMovePacket` | The object id, the position and the heading, taken when the packet is made. |
| `ActionFailed` | `0x1F` | `ActionFailedPacket` | The opcode alone. It answers every click, and tells the client it may leave the state in which it waits. |
| `MyTargetSelected` | `0xB9` | `MyTargetSelectedPacket` | The selected object's id, the colour (the level difference against an attackable creature, zero otherwise), and a zero. |
| `TargetSelected` | `0x23` | `TargetSelectedPacket` | The selector's id, the target's id, the selector's position, and a zero. Sent to the characters that see the selector. |
| `TargetUnselected` | `0x24` | `TargetUnselectedPacket` | The creature's id, its position, and a zero. Sent to the creature's own client and to the characters that see it. |
| `StatusUpdate` | `0x18` | `StatusUpdatePacket` | The creature's id, then the maximum HP and the current HP, each as an attribute pair. |
| `SpawnItem` | `0x05` | `SpawnItemPacket` | An item on the ground: the object id, the item id, the point, whether it stacks, the count, then the reference's two zero ints. |
| `DropItem` | `0x16` | `DropItemPacket` | An item that a creature has just dropped: the dropper's object id, then the item as `SpawnItem` writes it, then the reference's one. |
| `GetItem` | `0x17` | `GetItemPacket` | A pickup: the character, the item and the point it lay at. |
| `Attack` | `0x33` | `AttackPacket` | A swing: the attacker, the target, the damage, the flags byte (soulshot with the weapon's grade, critical, shield, miss), the attacker's point, a zero short for the hits that follow, the target's point. |
| `AutoAttackStart` | `0x25` | `AutoAttackStartPacket` | The creature that starts its automatic attack. |
| `AutoAttackStop` | `0x26` | `AutoAttackStopPacket` | The creature that stops its automatic attack. |
| `ValidateLocation` | `0x79` | `ValidateLocationPacket` (existing) | The position of an object the character has selected, sent before the selection when the object is not the character itself. |

The sandbox has no sitting, no mount, no private store, no cubics, no clan crest and no abnormal effect, so `CharInfo` writes the zeros the reference
writes for a character without them. `NpcInfo` sends the name and the title empty: the client names the NPC from its own table, as it does when the
reference's template does not ask for its server-side name. `PetInfo` and `SummonInfo` follow the same rule for the title of the summon, and the
summon's name is sent only by `SummonInfo`, as the reference does.

## Clicks and targets

The client clicks an object with `Action` (`0x04`): the object id, the point of the click, which the port reads and does not check, and the kind of click.
`RequestTargetCanceld` (`0x48`) asks to drop the target, with a short that says whether it is a plain request (zero) or a removal only.

- The object clicked is the character's target, or an object that the character sees in its own instance, or the character itself. Any other object is
  refused, and the client is answered with `ActionFailed`.
- A simple click selects the object, as the reference's `NpcClick` does on its first click. A second click on the selected creature starts the attack on
  it, when the creature is attackable and alive (`Player.Click`). A shift click only selects.
- A click on an item on the ground walks the character to it and takes it, as the reference's `ItemClick` sets the pickup intention; the item is not
  selected. A character already within reach takes it on its next thought.
- Every click ends with `ActionFailed`, as the reference's click handlers do, so the client never waits.
- The player-action flood protector of `FloodProtector.ini` guards a click, and a click it refuses is not answered, as the reference does.
- A target held by an effect (`LockedTarget`) is not dropped; the client is told with a line of text, the port's stand-in for the reference's system message.
- A plain request stops a cast that can still be stopped; otherwise it drops the target.
- A target is refused when it is not in the world, or when it is more than 3000 units away in height (the reference's guard against a target on another
  floor). A refused target clears the selection.

A character that a client drives gets a `PlayerAi` that thinks for it once per game tick, the same one the bridge's agents use. The client does not send
its attack; it sends one click, and the character's intelligence walks it into reach and strikes until the target dies or the attack is cancelled. A walk the
client asks for cancels that attack, as the reference's client move replaces the intention. The intelligence of a client's character has no other
behaviour: it does not follow a party member, pick up items or talk to NPCs, as the port does not have those.

## Items on the ground

A monster that a character kills rolls its death drop and either gives it to the killer or lays it on the ground, as the reference's `doItemDrop` does.
The port reads `DisableMonsterDrops` (`Rates.ini`), `AutoLoot`, `AutoLootRaids` and `AutoLootHerbs` (`Player.ini`), and `AutoDestroyDroppedItemAfter` and
`MultipleItemDrop` (`General.ini`). The shipped `Rates.ini` of the port sets `DisableMonsterDrops = False`, so the sandbox shows the drops, where the
reference ships `True`; see [configuration.md](configuration.md).

- With the matching automatic looting on, the item goes straight into the killer's inventory with an `InventoryUpdate`, and nothing is laid down.
- Otherwise one `GroundItem` is made per rolled entry, at a random point within 70 units of the corpse and 20 units above it, in the monster's instance.
  It is an object of the world like a creature: it stands in a region, it is shown to the characters that see it, and it is forgotten when it leaves.
  The characters that are there at the drop are shown `DropItem` with the killer's object id; a character that comes later is shown `SpawnItem`.
- The item is removed after `AutoDestroyDroppedItemAfter` seconds (`GroundItemTaskManager`); a value of 0 leaves it until the world ends.
- A click on it walks the character to it, and it is taken when the character is within 36 units plus its collision radius. The pickup sends `GetItem` to
  the character and to the characters that see it, removes the item from the world, and adds its count to the inventory.

The differences from the reference are recorded here: the reference's drop protection is not ported, so any character may take a drop at once; the
reference creates one item per point of a count when `MultipleItemDrop` is on and the item does not stack, while the port lays one item with the whole
count; the port does not apply `DeathDropChanceMultiplier`, the level gap or the occurrence limit to the roll (the `NpcDropTable` note), and it does not
read `AutoLootItemIds` or the flying rule; an `AutoLootHerbs` item goes to the inventory rather than being used at once, because the herb's skill is not
in the item handlers; and a picked-up item joins the inventory with a new object id, where the reference moves the item's own id, so the `GetItem` packet
and the `InventoryUpdate` that follows it name different object ids.

## A swing

`AttackFlow.Start` decides the whole hit when the attack starts, as the reference's `doAttack` does, so the `Attack` packet carries the damage that will
land half an attack later, and the client shows the swing at once. The packet goes to the attacker's own client and to the characters that see the
attacker through the region grid, in the attacker's instance. An attack of the port carries one hit, so the count of the hits that follow the first is
zero; the reference's dual, fist and pole attacks add a second hit there, and they are not ported.

The flags are the reference's `Hit` packing: `0x10` for a soulshot with the weapon's crystal grade in the low bits, `0x20` for a critical, `0x40` for a
shield that met the blow, and `0x80` for a miss. The grade is the weapon's, with S80 and S84 folded into S as the reference's `getCrystalTypePlus` folds
them, so the port's `ItemGrade` gives the same number.

The automatic attack is a flag on the creature, sent once with `AutoAttackStart` when the first blow of the fight lands, and sent as `AutoAttackStop`
when the intelligence leaves the attack intention or the creature dies. The target of a blow starts the flag as well, even on a miss, as the reference's
`onHitTimer` does. For a servitor the port broadcasts the summon's own start and stop, where the reference forwards the call to the owner's intelligence;
the packets name the same object either way.

## The HP of a target

`Creature.CurrentHp` is a property, and each change of its value sends the new HP to the characters that have selected the creature (its status
listeners), with `StatusUpdate`. The reference sends a change only when the bar would move; the port sends every change, which is more traffic and the same
bar. A character that stops targeting a creature is taken off its listeners, and a character that leaves the world is taken off the one it had selected,
without a packet.

## Servitors

A servitor is a `Summon`, not an `Npc`, and it shows in the same way: its owner is sent `PetInfo` when the servitor appears, and the others are sent
`SummonInfo`. Its walk, the HP it shows to a character that targets it, and its removal use the same packets as a monster's (`MoveToLocation` and
`StopMove` for the walk, `StatusUpdate` for the HP, `DeleteObject` for the removal). The reference's extra packets for a summon are not written: `PetStatusUpdate` for the owner's window, the
party's pet window, and the summon animation, which the value `1` (the default) leaves out.

## Where the code is

- `Clients/VisibilityServerPackets.cs`: `ViewPacket`, and the five packets of the first slice.
- `Clients/TargetServerPackets.cs`: `ActionFailed`, `MyTargetSelected`, `TargetSelected`, `TargetUnselected` and `StatusUpdate`.
- `Clients/SummonServerPackets.cs`: `PetInfo` and `SummonInfo`.
- `Clients/ItemServerPackets.cs`: `SpawnItem`, `DropItem` and `GetItem`.
- `Clients/AttackServerPackets.cs`: `Attack`, `AutoAttackStart` and `AutoAttackStop`.
- `Combat/AttackFlow.cs`: `Start` broadcasts the swing, `Tick` starts the automatic attack of a hit and of a character a blow was aimed at, and `HitFlags`
  packs the flags of the hit.
- `Clients/TargetClientPackets.cs`: the client's `Action` and `RequestTargetCanceld` (`GameClientOpcodes`, `GameClientPackets`).
- `Clients/GameClientTargets.cs`: `GameClient.ClickObject` (the refusal rule and the answer) and `GameClient.CancelTarget`.
- `Actors/PlayerTargets.cs`: `Player.SelectTarget` (the reference's `setTarget`), `Player.Click` and `Player.ForgetTarget`.
- `Actors/PlayerLoot.cs`: `Player.ReceiveItem`, `Player.HasRoomFor` and `Player.PickUp` (the reference's `doPickupItem`).
- `Actors/PlayerAi.cs`: the pickup intention, which walks to an item and takes it.
- `Actors/Attackable.cs`: the death drop (`GiveDrops`, `ShouldAutoLoot`, `DropOnGround`).
- `Items/GroundItem.cs`: the item on the ground.
- `Items/GroundItemTaskManager.cs`: the removal of an item when its time has passed.
- `Actors/Creature.cs`: `CurrentHp` (the change and its broadcast), `LastAttacker`, the status listeners, `MoveToLocation`, `StopMove`,
  `StartClientAutoAttack` and `StopClientAutoAttack`.
- `World/WorldVisibility.cs`: the visible set, the exchange, the spawn, the decay, the walk, the stop, the swing, the automatic attack and the two target
  broadcasts.
- `World/WorldRegistry.cs`: `Spawn`, `Decay`, `Relocate` and `SetInstanceId` call the exchange; the ground-item sweep joins the world here.
- `Actors/IPlayerNotifier.cs` and `Clients/GameClientNotifier.cs`: the notices and the packets they send. A character with no client has no notifier,
  and nothing is sent to it. A servitor is shown as `PetInfo` when its owner is the character the notifier belongs to.
- `Clients/GameClient.cs`: the notifier is set before the character spawns, and the character joins the player-intelligence task when it enters the
  world; leaving the world clears its target and removes it from that task (`LeaveWorld`).
- `Administration/AdminTarget.cs` and `AdminEditChar.cs`: the administrative target commands select through `SelectTarget`, so the administrator is shown
  the selection too, as the reference's `setTarget` does.
- `Data/NpcTemplates.cs` and `Actors/Npc.cs`: the radius and the height of an NPC come from its `collision` element. Until M3e an NPC had radius zero,
  which also shortened the reach of its attacks in the AI; that check now uses the template's radius, as the reference's does.

## What is not in this slice

- **The drops' protection and the item rates.** The reference protects a monster's drop from other characters for a few seconds; the port does not. The
  drop chance and amount are the datapack's, without `DeathDropChanceMultiplier`, the level gap or the occurrence limit (see the `NpcDropTable` note), and
  the reference's rule that creates one item per point of a count is not read.
- **The items a character throws away.** The port has no client packet for it and no producer; the ground item class would hold them as the monster's.
- **The second hit of a dual, fist or pole attack.** The reference adds it to the same `Attack` packet; the port's attacks carry one hit.
- **The stance task's stop.** The reference's `AttackStanceTaskManager` keeps a creature in combat for 15 seconds after its last attack and then sends
  another `AutoAttackStop`; the port has the stance as a timestamp and no task, so the stop comes from the intelligence.
- **The skill packets.** A cast, its animation and its damage numbers (`MagicSkillUse`, `MagicSkillLaunched`, `MagicSkillCanceled`) are not ported; the
  attack packets cover the physical swing only.
- **The pets** (`PetInfo` for a pet, `PetStatusUpdate`, the pet window of the party).
- **The arrival.** A move that arrives sends no `StopMove`: the port does not call `StopMove` when a creature arrives. The reference's behaviour on
  arrival has not been compared against a run.
- **The attackable flag of an NPC** is "the NPC is an `Attackable`" (the monsters and the guards), where the reference asks whether the NPC can be
  attacked by the viewer. **The castle crest, the level title and the localised names** are not written.

## Tests

- `WorldVisibilityTests` covers the spawn, the entry of a character, the instances, the walk out of view and back, the decay of a monster and of a
  character, the walk and the stop (to the walker and to the characters near it), the walk that is out of view, the change of instance, and the spawn and
  the decay of a servitor.
- `VisibilityPacketTests` reads the bytes of the five packets: the opcodes, the order of the fields, the offsets of the collision values, the length of
  the NPC info, and the name and the race fields of the character info.
- `TargetPacketTests` reads the bytes of `ActionFailed`, `MyTargetSelected`, `TargetSelected`, `TargetUnselected` and `StatusUpdate`.
- `SummonPacketTests` reads the bytes of `PetInfo` and `SummonInfo`: the opcodes, the summon type, the object id, the template id with its offset, the
  position, and the owner's name as the title.
- `PlayerTargetTests` covers the selection, the colour, the position correction, the status listener, the broadcast to the characters that see the
  selector, the change of target, the clearing, the height guard, the first and second click, the shift click, the dead creature and the forgetting.
- `GroundItemTests` covers the death drop on the ground and into the inventory, the disabled drops, the killer-less death, the pickup and its packets, the
  click that walks to the item, the removal by time and the settings.
- `ItemPacketTests` reads the bytes of `SpawnItem`, `DropItem` and `GetItem`.
- `AttackPacketTests` reads the bytes of `Attack`, `AutoAttackStart` and `AutoAttackStop`: the opcode, the order of the ids, the damage and the flags
  byte, the two points, the short of the hits that follow, and the length.
- `AttackFlowTests` covers the broadcast of the swing to the attacker and to the characters that see it and not to a character out of view, the automatic
  attack started by a landed hit and by a miss on a character, its stop when the intelligence leaves the attack and its stop on death.
- `NpcTemplateCollisionTests` reads the `collision` element, and a template without one has no radius and no height.
- The loopback `TargetClientTests` clicks a monster in view, reads the four answers in order, drops the target, and checks that a click on an unknown
  object is refused.

The layout tests are written from the reference writers, not from a run of the Java oracle. The real-client check is not run.
