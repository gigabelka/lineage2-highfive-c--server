# Movement

Movement is the part of the game that the trainer's actions reach first: `MoveTo` and `MoveRelative` move the agents of the RL bridge.
This page covers the port's movement after milestone M3c: a creature walks in a straight line, one step per game tick, and the server
checks the position that the client reports. The reference is `ref:java/.../entity/actor/Creature.java` (`moveToLocation`,
`updatePosition`, `stopMove`), `ref:java/.../taskmanagers/MovementTaskManager.java` and `ref:java/.../network/clientpackets/ValidatePosition.java`.

## Walking

`Creature.MoveToLocation(x, y, z, offset)` starts a walk. It refuses, and returns false, when the creature cannot move: it is dead, immobilised,
stunned, rooted, asleep or paralysed (`IsMovementDisabled`, which the effects of M6d set; the reference's overload and teleport checks are not
ported). It also refuses when the creature has no move speed (speed is units per second and comes from the calculators of M5, which include the
dexterity multiplier) or when the destination is outside the map. A walk to a point within the offset of the creature is refused too, because
there is nothing to walk.

With an offset the creature stops short of the point. The reference subtracts the height difference from the offset, keeps it at least
5 units, and walks `distance − (offset − 5)` units. So an offset of 300 on a 1000-unit walk ends 705 units away: the five units more than
asked make up for rounding, so the creature is in range after the last step.

The heading is set when the walk starts, in the client's units of 65536 per turn. The creature keeps that heading until it moves again or
it is stopped.

## Ticks

`MovementTaskManager` runs `UpdatePosition` on every moving creature once per game tick, which is 100 milliseconds. The creature moves
by `speed × ticks ÷ 10` units along the line, where the ticks are the ticks since its last update. The distance covered in a tick is
therefore `speed ÷ 10`, and a creature at 100 units per second covers 10 units per tick.

The position is kept as a double, so that a step of a few units is not lost to rounding; the integer position is what the rest of the
server reads.

A creature arrives on the first tick whose step would cover more than the distance left. A walk of 1005 units at 100 units per second
arrives on the 101st tick: after 100 ticks, 5 units are left, and the 101st step covers 10. On arrival the creature is put exactly on the
destination, its move is cleared, the movement task drops it, and `Arrived` is raised once.

`Arrived` is the hook for the AI, which reacts to it from M7 on.

## Stopping

`StopMove()` ends the move where the creature is, keeps the ground it covered, and does not raise `Arrived`. `StopMove(location)` also puts
the creature on the location, with its heading. A creature that is decayed while it moves is dropped at the next tick, without
`Arrived`, because it is no longer in the world.

## Ground-bound creatures

An attackable stays on the ground. If one step would change its height by more than 300 units, its move ends at once and it stays where it
was; the reference sends it back to its spawn here, which needs spawns (M7). The end is reported through `Arrived`, as the reference reports
the end of the move to the AI.

An attackable also stops when its region turns inactive, so that no walk continues in an area where the AI is off.

## Checking the client's position

The client reports its position while it walks. `ClientPositionCheck.Check` decides what the server does with a report, one branch per
decision of the reference's `ValidatePosition` packet:

| Case | Result |
|---|---|
| The client reports an empty position while the character is elsewhere | The report is dropped. |
| The reported height is outside ±20000 | The server restores the last position the client had. |
| A horizontal gap of 500 to 600 units, or a height gap of more than 200 units that is not followed | The server sends its own position to the client. |
| A height gap of more than 200 and less than 1500 units, and the client's height changed by less than 800 since its last report | The server follows the height and sends nothing. |
| The server's position is further from the report, in 3D, than the move speed (one second of movement) | The server moves to the report, with the higher of the two heights. |

The packet itself is M3d. The decision is a pure function so that each branch can be tested without a client.

## Deviations from the reference

- No geodata: every straight line is passable, and there is no path-finding. The branches of the reference that need geodata, doors,
  fences, water, flying, vehicles and blink are not ported. Path-finding comes with the geodata.
- One movement task at 100 ms for every creature. The reference runs players at 50 ms in their own pool.
- A move that arrives is cleared at once. The reference keeps it until the next move, so its `isMoving` reads true after arrival.
- Keyboard movement (the cursor-key path of `ValidatePosition`) is not ported; it arrives with the client packets of M3d.
- The broadcast of the move: `MoveToLocation` and `StopMove` go to the characters that see the creature, from M3e (see [visibility.md](visibility.md)).
