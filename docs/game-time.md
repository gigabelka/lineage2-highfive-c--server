# Game Time

The in-game clock is the time source of the game half. Movement integrates positions per tick, and the AI timeouts count ticks.
Day and night switch the skills that depend on them. This page covers `GameTimeTaskManager` after milestone M3c. The reference is
`ref:java/.../taskmanagers/GameTimeTaskManager.java`.

## The tick

A tick is 100 milliseconds: ten ticks make a real second. `GameTicks` is the number of ticks since local midnight of the day the server
started. The value is an `int` and wraps the way the reference's does, after about six years of uptime.

The clock is a periodic task on the scheduler at the same period. `Tick()` reads the time provider once and publishes the values; it is
the only writer, so the values of one tick are consistent with each other.

## The in-game calendar

One in-game day lasts four real hours: six in-game days in one real day. One in-game minute is therefore ten real seconds, one in-game
hour is ten real minutes, and the in-game day has 1440 minutes, which is 144,000 ticks.

| Value | Meaning |
|---|---|
| `GameTicks` | Ticks since local midnight. |
| `GameTime` | In-game minute of the day, 0 to 1439. |
| `GameHour`, `GameMinute` | `GameTime` split into hours and minutes. |
| `IsNight` | True from the first in-game hour up to, not including, the sixth. |
| `NightChanged` | Raised once when the night starts (`true`) and when it ends (`false`). |

The in-game time is a function of the real time since local midnight: the in-game minute is the real second count divided by ten, taken
modulo 1440. At 21:49 real time the in-game time is 10:55, which is what the host logs at that moment.

## Use by the other parts

- Movement reads `GameTicks` once per tick and compares it with the tick of its last update, so a creature is integrated at most once
  per tick (see [movement.md](movement.md)).
- `NightChanged` is for the day and night spawns and the Shadow Sense skill; neither exists yet, so nothing subscribes.
- The reference's `TICKS_PER_SECOND` constant is the basis of the speed arithmetic, which is why the clock exposes it.

## Deviations from the reference

- The reference runs the clock on its own thread with a sleep. The port uses the scheduler, so the clock shares the worker pool and a
  test can drive the clock by calling `Tick()`.
- The reference's clock lets the Shadow Sense effect and the day-night spawn manager react inside the tick. The port only raises the event;
  the reactions come with their features.
