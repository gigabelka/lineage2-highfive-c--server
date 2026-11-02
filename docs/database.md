# Database

The server stores its state in MySQL or MariaDB. This page covers how to prepare the C# schema, how the
installer behaves in each mode, and what differs between the shipped schema and the reference database.

## Why the C# server gets its own copy

The reference server and this port both run an object-id allocator with a start-up cleanup over the
same `characters` and `items` tables. Pointing both at one schema makes them hand out the same ids and
overwrite each other's rows. So the C# server runs against its own copy of the reference schema. The
reference database `l2jmobiush5` stays as it is: it is the oracle for behaviour questions.

The installer refuses to write to `l2jmobiush5` under any option.

## Preparing the copy

The reference database is never written to. These steps read it once and build the copy from a dump.

1. Dump the reference database (read only):

   ```
   mysqldump --single-transaction --routines --triggers --databases l2jmobiush5 --result-file=l2jmobiush5.dump.sql
   ```

2. Rename the database in a copy of the dump. Do not import the original file: its `USE` statement
   would send the rows back into the reference.

   ```
   sed 's/`l2jmobiush5`/`l2jmobiush5_cs`/g' l2jmobiush5.dump.sql > l2jmobiush5_cs.dump.sql
   ```

3. Create the database and import the copy:

   ```
   mysql -u root -e "CREATE DATABASE l2jmobiush5_cs DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci"
   mysql -u root < l2jmobiush5_cs.dump.sql
   ```

4. Install the shipped schema on top, in `existing` mode, so the installer reports any difference:

   ```
   dotnet run --project src/L2.Tools.DbInstaller -- install --database l2jmobiush5_cs --mode existing
   ```

5. Check for characters on removed Kamael classes (see below):

   ```
   dotnet run --project src/L2.Tools.DbInstaller -- check-kamael --database l2jmobiush5_cs
   ```

`Database.ini` already names `l2jmobiush5_cs` as the default database.

## The installer

`L2.Tools.DbInstaller` applies `sql/login` and then `sql/game`, each in file-name order (case-insensitive),
as the reference installer does. Options default to `config/Database.ini`; run `help` for the list.

| Mode | Runs | Skips | Use it for |
|---|---|---|---|
| `fresh` | everything | nothing | a new, empty database |
| `existing` | `CREATE TABLE` (tables that already exist are reported and left alone) | `DROP` (18 files), seed `INSERT`/`REPLACE` (42 statements), and missing indexes (reported, not created) | a database that already holds data |
| `auto` (default) | `fresh` for an empty or missing database, otherwise `existing` | | the common case |

`--recreate --yes` drops the database and starts over. Without `--yes` it is refused.

`existing` never changes an object that is already there. This is deliberate: a `DROP` would wipe a
table, a seed would duplicate rows, and an index added to a restored copy changes the copy away from the
reference. The installer lists declared indexes that are missing, so the operator decides.

Exit codes: `0` success, `1` a database or SQL error (the database may be partly installed), `2` a usage
error or a refusal, `3` `check-kamael` found characters on removed classes.

## Findings about the schema

Measured against the reference database on this machine (MariaDB 10.4.32):

- The shipped schema declares 116 tables, 10 indexes, 18 `DROP TABLE IF EXISTS` statements and 42 seed
  statements. A fresh install runs 186 statements and creates 116 tables.
- **The reference database lacks 7 of the 10 declared indexes.** Those are `characters.idx_createDate`,
  `characters.idx_accountName_createDate`, `character_hennas.idx_charId_classIndex`,
  `character_skills.idx_charId_classIndex`, `character_skills.idx_skillId_charId_classIndex`,
  `character_skills_save.idx_charId_classIndex_buffIndex` and `character_subclasses.idx_charId_classIndex`.
  The reference server runs without them. They only affect query speed; none is a unique constraint.
  `existing` reports them. A fresh install creates them.
- 7 tables are created without `IF NOT EXISTS`. In `existing` mode MySQL reports them as already present,
  and the installer counts them as such.

## Characters on removed Kamael classes

Kamael class ids 123 to 136 are not ported. A character that still holds one of them cannot load. The
game server refuses to start while such rows exist; that start-up check arrives with the game bootstrap
in milestone M3a. Until then, check manually:

```
dotnet run --project src/L2.Tools.DbInstaller -- check-kamael --database l2jmobiush5_cs
```

If it reports rows, review them first, then run `sql/maintenance/kamael-remove-characters.sql` against the
copy. The script deletes the affected `characters` and `character_subclasses` rows and carries a guard
that makes it match nothing on `l2jmobiush5`. The server's start-up cleanup then removes the dependent rows
in the other `character_*` tables.

## Start-up cleanup

On start-up the game half runs `DatabaseIdCleanup`, which is a port of the reference `DatabaseIdManager`:

- orphan removal (54 `DELETE` statements), and the reference offline reset (7 `UPDATE` statements) when
  `DatabaseCleanUp = True` in `IdManager.ini`;
- `UPDATE characters SET online = 0`, always;
- expiry of `character_instance_time` and restorable `character_skills_save` rows, always.

The SQL is copied from the Java source. The two wedding statements are left out because the wedding
feature is not ported. Cleanup statements that fail are logged and skipped, as in the reference. The character rows the game half writes are `characters`, `items`, since M10a the one `character_summons` row of a character's servitor (see [pets-and-summons.md](pets-and-summons.md)), since M9b the `character_item_reuse_save` rows of its running item delays, the `character_skills` rows of its learned skills and the `character_hennas` rows of its worn hennas; `character_summon_skills_save` is not written yet. The
read of used ids is different: if it fails, start-up stops, because allocating over ids of unknown use
would overwrite rows.

The cleanup changes the copy. That is expected for the C# schema. It must never run against
`l2jmobiush5`, and the installer's refusal rule plus the copy's name make that hard to do by accident.

## Testing

Database tests need a server and are skipped when `L2_TEST_MYSQL` is unset. Set it to a connection string
without a database, for example `Server=127.0.0.1;Port=3306;User ID=root;Password=`. Each test creates a
schema named `l2test_<random>` and drops it afterwards. They never touch `l2jmobiush5` or `l2jmobiush5_cs`.

Verified locally: MariaDB 10.4.32. Not yet verified: MySQL 8.4, which the CI job uses. The schema contains
a hex default (`title_color ... DEFAULT 0xECF9A2`) that MySQL 8 may treat differently. The first CI run on
MySQL 8.4 settles it.
