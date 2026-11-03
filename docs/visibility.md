# Visibility

Visibility decides what a character's client knows about the other objects: which characters and monsters it is shown, when they are removed,
and how their walks reach it. This page covers the first slice of milestone M3e: the packets that show a character or an NPC, the packet that removes
one, and the walk and its stop as the characters around a creature see them. The reference is `ref:java/org/l2jmobius/gameserver/entity/World.java`
(the region switch and the visible-object queries), `ref:java/org/l2jmobius/gameserver/entity/actor/Creature.java` (`stopMove`), and the packet writers
`CharInfo.java`, `AbstractNpcInfo.java`, `DeleteObject.java`, `MoveToLocation.java` and `StopMove.java` under `network/serverpackets/`. Their layouts are
the MIT ones.

## The rule

An object is seen by every character that stands in the 27 regions around it, in its instance. The regions decide it, not a radius, as in the reference.
`WorldVisibility.VisibleFrom` collects the spawned objects of those 27 regions that share the object's instance id, except the object itself. Visibility
is not stored per object, so there is no list of known objects to keep in step with the world.

Four events send packets, and each one is an exchange between an object and the objects around it:

- **A spawn.** The characters around the object are shown it, and the object is shown them. A character that enters the world is shown everything that
  stands near it at that moment.
- **A change of region or of instance.** The objects seen before the change and not after are forgotten; the objects seen after and not before are shown.
  The exchange runs in both directions, so a character is told about the objects that left its view and about its own change of view.
- **A decay.** The characters that saw the object forget it. The object's own client is not told, because it leaves the world as well.
- **A walk and a stop.** A walk sends `MoveToLocation` to the characters that see the walker, and the walker is not told, because its client moves
  itself. A stop sends `StopMove` to the same characters. `Creature.StopMove` always sends it, as the reference's `stopMove` does.

A teleport changes the instance and then the position, so it runs two exchanges. The client sees the intermediate view as well, which is a few more
packets than one exchange would send.

## The packets

All five are `ViewPacket`s: their payload does not depend on the client, so `Payload()` gives the bytes that a test checks without a connection.

| Packet | Opcode | Class | Content |
|---|---|---|---|
| `CharInfo` | `0x31` | `CharInfoPacket` | The position, the object id, the name, the race, the sex, the base class, the paperdoll item ids and augmentations, the walk and run speeds, the hair, the title, the clan id and the states, then the trailing block the reference writes. |
| `NpcInfo` | `0x0C` | `NpcInfoPacket` | The template id plus 1000000, the attackable flag, the position, the speeds, the collision radius and height (from the template), no weapons, the state flags, an empty name and an empty title, then the trailing block. |
| `DeleteObject` | `0x08` | `DeleteObjectPacket` | The object id, then a one: the object disappears, it does not dismount. |
| `MoveToLocation` | `0x2F` | `CreatureMoveToLocationPacket` | The object id, the destination, then the origin. The origin is taken when the packet is made, so a later step of the walk does not change it. |
| `StopMove` | `0x47` | `CreatureStopMovePacket` | The object id, the position and the heading, taken when the packet is made. |

The sandbox has no sitting, no mount, no private store, no cubics, no clan crest and no abnormal effect, so `CharInfo` writes the zeros the reference
writes for a character without them. `NpcInfo` sends the name and the title empty: the client names the NPC from its own table, as it does when the
reference's template does not ask for its server-side name.

## Where the code is

- `Clients/VisibilityServerPackets.cs`: the five packets and their base.
- `World/WorldVisibility.cs`: the visible set, the exchange, the spawn, the decay, the walk and the stop.
- `World/WorldRegistry.cs`: `Spawn`, `Decay`, `Relocate` and `SetInstanceId` call the exchange.
- `Actors/Creature.cs`: `MoveToLocation` and `StopMove` call the walk and the stop.
- `Actors/IPlayerNotifier.cs` and `Clients/GameClientNotifier.cs`: the four notices (`SeeObject`, `ForgetObject`, `SeeMove`, `SeeStop`) and the packets
  they send. A character with no client has no notifier, and nothing is sent to it.
- `Clients/GameClient.cs`: the notifier is set before the character spawns, so the character is shown what stands near it.
- `Data/NpcTemplates.cs` and `Actors/Npc.cs`: the radius and the height of an NPC come from its `collision` element. Until M3e an NPC had radius zero,
  which also shortened the reach of its attacks in the AI; that check now uses the template's radius, as the reference's does.

## What is not in this slice

- **Items on the ground** (`SpawnItem`, `DropItem`) and **summons** (`SummonInfo`). A servitor is a `Summon`, not an `Npc`, so it is not shown to its
  owner or to anyone else yet. The pets and the traps wait with them.
- **The status-update broadcast**, which shows the HP bars of other objects, and the target packets `Action` and `RequestTargetCanceld`, which are not
  ported.
- **The arrival.** A move that arrives sends no `StopMove`: the port does not call `StopMove` when a creature arrives. The reference's behaviour on
  arrival has not been compared against a run.
- **The attackable flag of an NPC** is "the NPC is an `Attackable`" (the monsters and the guards), where the reference asks whether the NPC can be
  attacked by the viewer. **The castle crest, the level title and the localised names** are not written.

## Tests

- `WorldVisibilityTests` covers the spawn, the entry of a character, the instances, the walk out of view and back, the decay of a monster and of a
  character, the walk and the stop, the walk that is out of view, and the change of instance.
- `VisibilityPacketTests` reads the bytes of the five packets: the opcodes, the order of the fields, the offsets of the collision values, the length of
  the NPC info, and the name and the race fields of the character info.
- `NpcTemplateCollisionTests` reads the `collision` element, and a template without one has no radius and no height.

The layout tests are written from the reference writers, not from a run of the Java oracle. The real-client check is not run.
