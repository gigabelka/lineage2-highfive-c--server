# World Model

The world is the set of objects that stand somewhere on the map: characters, monsters and, later, items on the ground. This page
covers the part of the world model that exists after milestone M3a: the object hierarchy as far as it is ported, the region grid,
the activation of regions, the visibility of objects, and the registry that keeps all of them consistent. The reference description
is `ref:docs/10-game-world-model.md`; the reference code is `ref:java/.../entity/World.java`, `WorldRegion.java` and `WorldObject.java`.

## Object hierarchy

| Class | Status |
|---|---|
| `WorldObject` | Ported: id, name, position, heading, instance id, spawned flag, region. |
| `Creature` | Ported: movement (see [movement.md](movement.md)). Stats, effects and skills come later. |
| `Playable` | Ported as a marker: only playable objects activate regions. |
| `Player` | Ported: object id, character id, account. The character record comes in M3d. |
| `Summon` | Ported as an abstract class with its owner, its intelligence and its placement beside the owner. The servitor is `Servitor` (M10a, see [pets-and-summons.md](pets-and-summons.md)); the pets come in M10b. |
| `Npc` | Ported: template id. The template comes from the datapack in M4. |
| `Attackable` | Ported as an abstract class. It stops when its region goes inactive. Aggro comes in M7. |

The reference's type tree has about 60 more classes (monsters, guards, folk, doors, vehicles and so on). None of them is ported. The
reference answers "what kind of object is this" with an enum of 87 instance types and with `isX()` helpers. The port uses the class
hierarchy and pattern matching; the two agree for every class that is ported.

## Registry

`WorldRegistry` is the one place where objects enter and leave the world. It owns:

- every spawned object, by object id;
- every spawned player, by object id (the reference also keeps good and evil sets; they follow the faction system, which is
  optional and not ported);
- the instances, including the two reserved ones (see [instances.md](instances.md));
- the region grid, the in-game clock and the movement task.

Spawn and decay are the only ways an object enters or leaves the registry. A spawn that fails leaves the object exactly as it was: an
object id that is already taken is refused before any state changes, and so is a spawn point outside the map or an instance that does
not exist.

Coordinates are clamped on spawn, as the reference does: a point more than the map edge away is moved 5000 units inside it. A move of a
spawned object to a point outside the map is refused with `ArgumentOutOfRangeException`, and the position does not change.

## Region grid

The map is cut into regions of 2048 × 2048 units horizontally and 2000 units vertically. `WorldGeometry` holds the reference's
constants: tiles of 32768 units, tile zero at (20, 18), the map from tile (11, 10) to tile (26, 26), and a height range of −16000 to
16000. The grid is therefore 256 × 272 × 16 regions, which is 1,114,112 cells. The reference builds all of them at start-up; the port
creates a region the first time something needs it. A region that nothing has entered costs nothing, and the answers are the same.

Each region knows its 3 × 3 × 3 neighbourhood, clipped to the grid: 27 regions in the middle, 8 in a corner. The region itself is first
in that list. The neighbourhood is three-dimensional, so a region one slice above or below is a neighbour: a character on a staircase
sees the monsters on the floor above.

## Activation

Regions are normally inactive, which switches the AI of their objects off. A region becomes active in two ways:

- when a playable object (a player or a summon) enters it, the region is active at once;
- when a neighbouring region activates, it is turned on after `GridNeighborTurnOnTime` (1 second). The delay is there so that a
  character who only crosses a region does not wake the whole area.

An active region turns off after `GridNeighborTurnOffTime` (90 seconds), but only when no playable object stands in its neighbourhood
at that moment. A playable object that comes back before the timer fires keeps the area on: the timer checks the neighbourhood when it
fires, not when it was set. Setting `GridsAlwaysOn = True` keeps every region active and schedules no timers, as in the reference.

When a region turns on or off, every object inside it is told through `OnRegionActivityChanged`. An attackable stops moving when its
region turns off; the rest of its AI switch-off (target, aggro, spawn return) comes with the AI in M7.

The reference also counts active neighbours to answer "may this region use geodata", a question the port does not ask yet; the counter
is not kept.

## Visibility

Visibility is not stored per object. An object sees the objects that stand in its 27 regions, filtered by three rules: the candidate
is not the object itself, it is of the requested type, and it has the same instance id. `WorldRegistry.GetVisibleObjects<T>` and
`GetVisibleObjectsInRange<T>` answer that question, the second with a 3D distance limit.

Two consequences follow. An object in an inactive region is still visible: activation controls the AI, not the view. And two instances
can hold objects at the same coordinates without seeing each other, because the regions are shared and the filter compares instance ids.

The reference's region switch sends delete-object packets to the old neighbourhood without an instance check. The port's switch will
filter by instance too, when the packets arrive in M3d. Nothing sends packets yet, so the question does not arise in this milestone.

## Concurrency

The grid, each region, the object maps and the instance occupancy are guarded by locks. The rule that keeps them free of deadlock is
that a region never calls out while it holds its own lock: it copies its objects first and then notifies them. Two regions are never
locked together. A creature's movement lock is taken before region locks, never after.

## Deviations from the reference

- The grid is built lazily (see above).
- Visibility is a query, not a broadcast: the packet helpers of M3d will take the same iteration.
- The region neighbour counter is not kept, because nothing reads it without geodata.
- Object types are the class hierarchy, not the 87-value enum.
- A failed spawn is refused before any state change; the reference's spawn sets fields first.
