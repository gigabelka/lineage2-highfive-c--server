# Visibility

Visibility decides what a character's client knows about the other objects: which characters, monsters and servitors it is shown, when they are removed,
how their walks reach it, and which target it has selected and what HP the target has. This page covers milestone M3e: the packets that show a character,
an NPC or a servitor, the packet that removes one, the walk and its stop, the target packets and the status update of a target. The reference is
`ref:java/org/l2jmobius/gameserver/entity/World.java` (the region switch and the visible-object queries),
`ref:java/org/l2jmobius/gameserver/entity/actor/Creature.java` (`stopMove`, `broadcastStatusUpdate`), `ref:java/org/l2jmobius/gameserver/entity/actor/Player.java`
(`setTarget`), `ref:java/org/l2jmobius/gameserver/entity/actor/Summon.java` (`broadcastNpcInfo`, `sendInfo`), the click handler
`ref:dist/game/data/scripts/handlers/actions/click/NpcClick.java`, and the packet writers and readers under `network/serverpackets/` and
`network/clientpackets/`. Their layouts are the MIT ones.

## The rule

An object is seen by every character that stands in the 27 regions around it, in its instance. The regions decide it, not a radius, as in the reference.
`WorldVisibility.VisibleFrom` collects the spawned objects of those 27 regions that share the object's instance id, except the object itself. Visibility
is not stored per object, so there is no list of known objects to keep in step with the world.

Five events send packets, and each one is an exchange between an object and the objects around it:

- **A spawn.** The characters around the object are shown it, and the object is shown them. A character that enters the world is shown everything that
  stands near it at that moment. A servitor is shown to its owner as a pet and to the other characters as a summon.
- **A change of region or of instance.** The objects seen before the change and not after are forgotten; the objects seen after and not before are shown.
  The exchange runs in both directions, so a character is told about the objects that left its view and about its own change of view.
- **A decay.** The characters that saw the object forget it. The object's own client is not told, because it leaves the world as well.
- **A walk and a stop.** A walk sends `MoveToLocation` to the characters that see the walker, and to the walker itself. A stop sends `StopMove` to the same
  characters. `Creature.StopMove` always sends it, as the reference's `stopMove` does. The walker is told too because the reference's broadcast reaches
  the player it is sent from (`Player.broadcastPacket` sends the packet to the player first). A walk that a client asks for is therefore echoed to it,
  and a walk the server starts for a character, such as one made by its attack, reaches its client.
- **A selection and a change of HP.** The character that selects a creature is shown the selection, the creature's position is corrected, and the HP of
  the creature is sent. The characters that see the selector are shown the selection. A change of the HP of a creature is sent to the characters that
  have selected it, and to no one else. Clearing a target is shown to the character and to the characters that see it.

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
- `Clients/TargetClientPackets.cs`: the client's `Action` and `RequestTargetCanceld` (`GameClientOpcodes`, `GameClientPackets`).
- `Clients/GameClientTargets.cs`: `GameClient.ClickObject` (the refusal rule and the answer) and `GameClient.CancelTarget`.
- `Actors/PlayerTargets.cs`: `Player.SelectTarget` (the reference's `setTarget`), `Player.Click` and `Player.ForgetTarget`.
- `Actors/Creature.cs`: `CurrentHp` (the change and its broadcast), the status listeners, `MoveToLocation` and `StopMove`.
- `World/WorldVisibility.cs`: the visible set, the exchange, the spawn, the decay, the walk, the stop and the two target broadcasts.
- `World/WorldRegistry.cs`: `Spawn`, `Decay`, `Relocate` and `SetInstanceId` call the exchange.
- `Actors/IPlayerNotifier.cs` and `Clients/GameClientNotifier.cs`: the notices and the packets they send. A character with no client has no notifier,
  and nothing is sent to it. A servitor is shown as `PetInfo` when its owner is the character the notifier belongs to.
- `Clients/GameClient.cs`: the notifier is set before the character spawns, and the character joins the player-intelligence task when it enters the
  world; leaving the world clears its target and removes it from that task (`LeaveWorld`).
- `Administration/AdminTarget.cs` and `AdminEditChar.cs`: the administrative target commands select through `SelectTarget`, so the administrator is shown
  the selection too, as the reference's `setTarget` does.
- `Data/NpcTemplates.cs` and `Actors/Npc.cs`: the radius and the height of an NPC come from its `collision` element. Until M3e an NPC had radius zero,
  which also shortened the reach of its attacks in the AI; that check now uses the template's radius, as the reference's does.

## What is not in this slice

- **Items on the ground** (`SpawnItem`, `DropItem`). The port has no object that is an item on the ground, and no producer of one: a monster's drop is
  rolled and then discarded, because nothing listens to it. The shipped `config/Rates.ini` sets `DisableMonsterDrops = True`, so the reference drops nothing
  with that setting, and the port does not read the key. Whether the sandbox drops items is a decision of the configuration, not of this page; the
  consequence is recorded in `PLAN.md`.
- **The attack packets.** A client shows its own swing, its damage numbers and the animation of another's swing from `Attack` (`0x05`),
  `AutoAttackStart` and `AutoAttackStop`, which are not ported. The M5 real-client check needs them.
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
- `NpcTemplateCollisionTests` reads the `collision` element, and a template without one has no radius and no height.
- The loopback `TargetClientTests` clicks a monster in view, reads the four answers in order, drops the target, and checks that a click on an unknown
  object is refused.

The layout tests are written from the reference writers, not from a run of the Java oracle. The real-client check is not run.
