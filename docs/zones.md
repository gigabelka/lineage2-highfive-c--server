# Zones

This page covers the zones of M7: the shapes, the loader of the datapack's zone files, the flags a zone sets on the creatures inside it, the
types of zone that the sandbox set uses, and the periodic work of the damage and effect zones. The reference's code is
`ref:java/.../entity/zone/` (the zone types and the shapes) and `ref:java/.../managers/ZoneManager.java` (the loader and the index).
Where the port differs, the difference is listed below, and the page says what is not ported.

## What the port does

The zones are in `src/L2.GameServer/Zones/`.

- **Shapes** (`Forms/`). `ZoneCuboid`, `ZoneCylinder` and `ZoneNPolygon` answer whether a point is inside, between the zone's two heights,
  both included. A cuboid's east and south edges are outside, as `java.awt.Rectangle` has them, and a polygon's point test is the crossing
  count of `java.awt.Polygon.contains`, so a point on an edge is decided as the reference decides it.
- **Types.** `ZoneType` is the base: the creatures inside, the target (`targetClass`), the level range, the enabled state (`default_enabled`),
  the instance template (`instanceId`), and the enter and exit hooks. The ten types of the datapack are in `Zones/Types/`: `PeaceZone`,
  `ArenaZone`, `NoPvPZone`, `TownZone`, `NoRestartZone`, `ConditionZone`, `RespawnZone`, `DamageZone`, `EffectZone` and `BossZone`.
- **Flags.** A creature holds one counter for each `ZoneId` flag. A zone that sets a flag adds one to its counter when a creature enters, and
  takes one away when it leaves, so two zones that set the same flag keep it until both are left. `Creature.IsInsideZone` reads the counters
  with the reference's two special cases: the PvP flag is not held where the peace or no-PvP flag is, and the peace flag is not held in a PvP
  instance.
- **Loader.** `ZoneManager.Load` reads the top-level XML files of `data/zones`, each checked against its schema, and skips a file whose list is
  disabled. A zone with no id takes one from 300000 up, as the reference does. A later zone with the same id replaces the earlier one. A zone
  whose type the port does not implement, whose shape is not valid, or one of whose parameters it does not read is logged and left out, and the
  rest of the file loads. The peace mode comes from `General.ini` (`PeaceZoneMode`, see `ZoneSettings`).
- **Index.** The zones are indexed by the cells of 2048 units that their shapes' boxes cover. A creature is checked against the zones of its own
  cell and against the zones it is already in, so a move does not scan the 1,727 zones of the datapack.
- **Membership.** `Creature.RevalidateZone` checks the zones at the creature's position. It runs when a creature spawns, when it is relocated (a
  move or a teleport), and when it leaves the world, which takes it out of every zone. A creature that has moved less than 100 units since its last
  check is not checked again, as the reference does (`revalidateZone`).

## The periodic work

`DamageZone` and `EffectZone` have work that runs on a schedule: a first run after the initial delay, then one every reuse. The schedule is
`ZoneTimer`, in game ticks of 100 ms. A zone asks `ZoneTaskManager` to run it when the first creature enters, and the task runs it on the
game tick until the zone is empty. The reference runs one scheduled task per zone; the port runs one task for all of them.

- **`DamageZone`** drains HP and MP from the characters inside it (`dmgHPSec`, `dmgMPSec`), and only from characters: its default target is the
  playable creatures, and a monster is not damaged. The damage is multiplied by the `DamageZoneVuln` statistic, as the reference does. A zone
  with a `castleId` never runs, because a castle's zone is active only during a siege and the port runs no siege; that is the reference's
  behaviour when no siege is in progress.
- **`EffectZone`** gives its skills (`skillIdLvl`, pairs of id and level) to the characters inside, each run, with the chance of the zone
  (`chance`). A skill is given when its conditions hold, unless the zone bypasses them, and when the character does not have it yet. The
  character holds the altered flag while it is inside, and the danger flag when the zone shows it. `removeEffectsOnExit` takes the skills off
  when the character leaves. A skill whose effect is not ported yet stops the run of its zone, and the zone logs it.

## The other types

- **`PeaceZone`** holds the peace flag on its creatures unless the peace mode is 2, and the no-store flag when `allowStore` is false. Peace keeps
  two playable creatures from attacking each other: `Creature.IsInsidePeaceZone` is checked by the attack flow, and a monster is never kept
  from a character by a peace zone, because the reference's rule is for playable creatures only.
- **`NoPvPZone`** holds the no-PvP flag, which keeps the same two creatures apart as the peace flag does.
- **`ArenaZone`** holds the PvP flag. **`TownZone`** holds the town flag and keeps `townId` and `taxById`, which nothing reads yet.
- **`NoRestartZone`** holds the no-restart flag on a character. The reference's check at login, which sends a character away after a long
  absence, is not ported. The reference ignores `instanceId` in this type, and so does the port.
- **`ConditionZone`** holds the no-bookmark and no-item-drop flags when its parameters name them, and the bookmark and the drop do not read the
  flags yet.
- **`RespawnZone`** keeps the respawn point of each race. The port's respawn does not read it: the sandbox point of `Custom/Sandbox.ini` is the
  respawn of every character whatever its race (PLAN.md, M3d), so a death inside one of these zones still returns the character to the sandbox point.
- **`BossZone`** teleports a character that enters it without being admitted to the point the zone names (`oustX`, `oustY`, `oustZ`, all three
  needed), or else to the town point the world gives. A monster is not teleported. The admission rule is the reference's: a character the boss
  admitted, with a re-entry time that has not passed, is let in; an admitted character without one is refused and taken off the list. The
  port writes no re-entry times and has no code that admits anyone yet, so every entry is refused until the grand boss AI and the logout records
  are ported. A summon is not refused, because summons are not ported.

## Relation to the datapack

`data/zones` holds 21 files and 1,727 zones (by type: `ConditionZone` 1,081, `EffectZone` 220, `RespawnZone` 147, `PeaceZone` 101,
`NoRestartZone` 80, `DamageZone` 36, `TownZone` 21, `ArenaZone` 17, `NoPvPZone` 16, `BossZone` 8). 79 of them are disabled by default, and 24
are castle zones of the `DamageZone` type. The tests read the counts from the files and compare them with what the loader makes
(`ZoneDatapackTests`, in the integration project), so a changed file changes the expectation with it.

The sandbox start point, (82512, 148649, -3495), lies inside no loaded peace zone, and a test checks it.

## Differences from the reference

- The reference's index is a grid of 32768 units built over the whole map; the port's cells are 2048 units. The result is the same: the zones
  that hold a point are found.
- The reference's zone classes are created by name through reflection; the port's are created by a table of names (`ZoneManager.CreateType`),
  so a name the port does not implement is a logged skip, not a crash.
- The reference refreshes the players inside a no-PvP zone when the zone is enabled again. The port's enabled zone takes its creatures at their
  next move.
- The karma exception of the peace rule is not ported: it needs karma, which comes with the PvP milestone (O1). The rest of the peace rule,
  including the PvP instance, is.

## What is not here

- The `ZoneId` flags of the features that are not ported are kept in the enum but no code sets or reads them: the fishing, the siege and the
  fortress flags, the water and the landing flags, and the Olympiad stadium.
- The castle, the clan-hall, the fort, the residence and the siege zones, and the territory and spawn-territory zones, which are not loaded.
  The datapack's castle `DamageZone`s are loaded, and do not run.
- The `ZoneRespawn` spawn points and the race-specific respawn in a `RespawnZone` (see above).
- The client packets that a zone sends, such as the system message on entering an arena.

## Licensing

Several of the reference files this page follows carry the GNU General Public License header, not the MIT one: `ZoneType.java`, `ZoneForm.java`,
`ZoneId.java`, `ZoneRegion.java`, `ZoneRespawn.java`, and the zone types `PeaceZone`, `TownZone`, `ArenaZone`, `NoRestartZone`, `ConditionZone`,
`RespawnZone`, `DamageZone`, `EffectZone` and `BossZone`. The port's files that follow them keep their headers as they were written, which name
the MIT license; that does not match the source. The decision on how the license is recorded is open (see PLAN.md, *Licensing*).
