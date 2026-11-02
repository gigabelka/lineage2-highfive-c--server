# Parity harness

Compares the C# port with the Java reference server as the oracle, as PLAN.md's M11 exit criterion requires. The
reference tree is never modified and the reference database `l2jmobiush5` is never written by the port: the oracle
gets its own copy of the database and its own copy of the deployed server tree.

## The oracle

1. Start MariaDB (`C:\xampp\mysql\bin\mysqld.exe` with `C:\xampp\mysql\bin\my.ini`).
2. Dump the reference database read-only and restore it under another name:

   ```
   mysqldump -u root --single-transaction --routines --events --result-file=C:\l2-parity\l2jmobiush5.sql l2jmobiush5
   mysql -u root -e "DROP DATABASE IF EXISTS l2jmobiush5_oracle; CREATE DATABASE l2jmobiush5_oracle DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci;"
   cmd /c "C:\xampp\mysql\bin\mysql.exe -u root l2jmobiush5_oracle < C:\l2-parity\l2jmobiush5.sql"
   ```

3. Copy the deployed tree (`C:\L2J_Mobius_CT_2.6_HighFive`, 145 MB) to `C:\l2-parity\oracle-server`.
4. In the copy only:
   - `game\config\Database.ini` and `login\config\Database.ini`: replace `l2jmobiush5?` in the URL with
     `l2jmobiush5_oracle?`;
   - `game\config\Interface.ini` and `login\config\Interface.ini`: `EnableGUI = False`;
   - `game\config\Custom\RlBridge.ini` already has `Enabled = True` and `Port = 50051`.
5. Start the login server, then the game server, from their directories:

   ```
   java <login\java.cfg> -jar ../libs/LoginServer.jar
   java <game\java.cfg>  -jar ../libs/GameServer.jar
   ```

   `GameServer.jar` is not rebuilt: the deployed jar is the oracle. The patched class used to print the physical
   damage inputs during the M11 diagnosis is in `C:\l2-parity\patch`; it is not needed for a normal run.

6. The bridge answers on `127.0.0.1:50051`. Stop the oracle before starting the C# host: both bind the same ports.

## The C# server

```
dotnet run --project src/L2.Host -- --role both
```

It uses `config/` and `data/` from this repository and the `l2jmobiush5_cs` database. The bridge is enabled in
`config/Custom/RlBridge.ini`.

## Running a scene

The trainer's venv is `C:\Users\viktor\.venvs\l2-rl` (Python 3.12, the reference `requirements.txt`). The scripts
import the reference `shared.l2env` client and `human.party_profile` unchanged; `--python-root` points at the
reference checkout.

```
python tools/parity/parity_scene.py exact --prefix ParityA --out java-exact.json
python tools/parity/parity_scene.py exact --prefix ParityA --out cs-exact.json
python tools/parity/parity_compare.py exact java-exact.json cs-exact.json

python tools/parity/parity_scene.py stat --prefix ParityStat --runs 100 --out java-stat.json
python tools/parity/parity_scene.py stat --prefix ParityStat --runs 100 --out cs-stat.json
python tools/parity/parity_compare.py stat java-stat.json cs-stat.json
```

Use a fresh `--prefix` for each capture pair: a character that already exists is loaded with its stored place,
vitals and items, which is the reference's behaviour but not a fresh creation. The exact scene calls `Reset` after
creation, so the comparison starts from full vitals either way.

## What is compared

**Exact.** The server version, the party size, the roster, the level and experience, the maximum HP, MP and CP,
the weapon, the item list (template id, count, paperdoll slot and enchant), the skill list (id, reuse and disabled
flag), the effect ids and their remaining times (within 1.5 s, because the cast is wall-clock bound), the mage's
servitor and its maxima, the `Reset` invariants (`keep_buffs` keeps the buffs and strips the debuffs, an empty id
list means every agent, the monsters are not touched), that an agent moves and an attack lands after the first
`Reset`, and the `Stats` counters (`agents`, `tracked_npcs`; `world_objects` is not compared because the reference
server spawns its whole world while the port spawns on demand).

**Statistical.** One Timak Orc Soldier against the tank and the DD, N runs. The per-hit damage and the ticks to
kill are compared as mean ± sigma. Damage keeps PLAN.md's 2 % floor. Ticks to kill carry the wall-clock attack
start and the random damage spread, so their tolerance is the larger of 2 % and twice the standard error of the
difference; the sigma bands must overlap in both cases.

## Result

With the oracle on its own copies (100 runs per server):

- exact: **PASS**, 68 checks;
- damage per hit: Java 206.78 ± 68.67 (n 865) against C# 202.89 ± 65.39 (n 886), 1.88 % apart, inside 2 %;
- ticks to kill: Java 33.10 ± 6.22 (n 100) against C# 33.96 ± 6.70 (n 100), 0.86 ticks apart, below twice the
  standard error of the difference (p ≈ 0.35), with overlapping bands: **PASS**.

## Differences found by this harness

- Class-learned passives were not applied at all (`Player.LearnSkill` now applies them, as the reference's
  `addSkill(skill, true)` does).
- NPC template `skillList` passives were not applied to monsters or servitors (`NpcTemplateSkills`).
- A stat function with a condition (the `<using kind>` of the weapon masteries) made its whole passive fail to
  build (`EffectFuncs` now keeps the condition and evaluates it when the statistic is calculated).
- The bridge handed the agent's items out after the class skills were taught, so the weapon-conditional bonuses
  were evaluated against the starting kit; the reference hands them out first (`AgentFactory.Create`).

These four account for the maximum MP of the casters, the servitor's maximum HP and the attack values of the tank
and the DD, which were the exact and statistical differences the first runs showed.

Applying the class passives also exposed a wrong wait in the summon bridge tests: a mage with no robe has
`Spellcraft`'s half casting speed, so the 15-second Summon Kat the Cat cast takes about 28.7 seconds, as it does in
the reference, and `BridgeSummonTests` now waits 32 seconds.
