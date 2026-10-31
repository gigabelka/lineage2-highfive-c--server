# Instances

An instance is a copy of a part of the world that is hidden from everything outside it. The map and the regions are shared; every
object carries an instance id, and the registry hides objects of another instance from every traversal. This page covers what the
port does after milestone M3b. The reference description is `ref:docs/21-instanced-dungeons.md`, and the code is
`ref:java/.../managers/InstanceManager.java` and `ref:java/.../entity/instancezone/Instance.java`.

## Ids

| Id | Meaning |
|---|---|
| `-1` | Multiverse. Reserved. An object is never assigned it, and `SetInstanceId(-1)` returns false. |
| `0` | Universe: the shared world. Every object starts here, and it keeps no occupancy list. |
| `300000` and up | Dynamic instances, allocated in order. An id already in use is skipped. |

The reference can also create an instance with an explicit id from a template (`createInstanceFromTemplate`), which only an admin
command calls. The port has no templates and no explicit ids.

## Creating and destroying

`IInstanceManager.CreateInstance(pvp, exitLocation)` allocates the next free id and registers an empty instance. The exit location is
where the occupants go when the instance is destroyed, and it must lie inside the map, or the call throws. The RL bridge's
`CreateInstance(x, y, z, pvp)` maps onto it directly: the coordinates are the exit, and the flag is `pvp`. The bridge creates the instance
with no template and with no emptying timer, as the reference's `EpisodeManager` does.

`DestroyInstance(id)` does four things, in this order:

1. removes every NPC of the instance from the world, which also takes it out of the instance's list;
2. sends every occupant to the exit location in the shared world (instance 0), and drops occupants that are no longer online from the list;
3. removes the instance from the registry;
4. returns true.

It returns false, and changes nothing, for the reserved ids and for an unknown id. A second call on the same id returns false.

## Occupancy

`InstanceWorld` keeps the ids of its players and the NPCs placed in it. The registry maintains both whenever an object's instance id
changes: a player who enters an instance is added, and a player who leaves is removed. The shared world keeps no list, because every object
starts there. An NPC is removed from its instance when it decays, so a destroyed instance never holds a dead NPC.

A player who disconnects keeps its instance id. The reference's `RestorePlayerInstance` option decides whether the occupancy survives
the logout; the shipped configuration sets it, so the port will keep the occupancy when the character leaves the world, in M3d. That option
is read there.

## Teleporting

`WorldRegistry.Teleport(obj, x, y, z, instanceId)` moves an object into an instance and to a point in one step. A destination outside the
map is refused before anything changes, and an instance that does not exist makes the call return false. The reference's teleport is
richer: it re-rolls the coordinates until the point is passable, broadcasts the teleport to the surrounding players, and validates zones.
Passability needs geodata, and the broadcast needs the packets of M3d, so only the instance change and the move are ported here.

## PvP flag

`InstanceWorld.Pvp` is stored and never changed after creation. Its meaning in the reference is "no peace restriction inside the
instance". Peace zones are not loaded in the sandbox, and the damage path that reads the flag comes in M5. The flag does not enable PvP
karma, which belongs to the optional milestone O1.

## Deviations from the reference

- No templates, no spawn groups, no doors, no timers. The bridge does not use them. They come with the datapack and its loaders.
- No allowance list and no script facade: nothing in the port calls them. `InstanceWorld` is the engine's data object only.
- No re-entry store (`character_instance_time`). It is a script-side check in the reference, and no script exists yet.
- No ejection of a dead player after the eject time. Death comes in M3d.
- The reference's `setInstanceId` returns nothing and silently ignores an unknown instance; the port returns false.
- The reference's teleport and destruction broadcast to players. The port's destruction moves objects without packets until M3d.
