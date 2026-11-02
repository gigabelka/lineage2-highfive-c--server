# Appendix E — database schema

The schema is the reference's, copied into `sql/` unchanged in layout (see [database.md](database.md)). This appendix lists what the port reads
and writes at run time, and which columns it uses. The authoritative definition of a table is its file in `sql/game/` or `sql/login/`; the full
reference description is `ref:docs/appendix-e-database-schema.md`.

The C# server runs against its own schema, `l2jmobiush5_cs` by default. The reference server keeps `l2jmobiush5` and is the oracle; the two never
share a schema, because each runs its own object-id allocator over the same tables.

## Tables in use

### `accounts` (login half)

Read by `MySqlAccountStore.FindAsync`; written on creation, login, a last-server change, an access-level change, a password change and a traceroute.

| Column | Use |
|---|---|
| `login` | The account name, lower-case. |
| `password` | SHA-1 + Base64, in `accounts.password`. |
| `accessLevel` | The character's administrative level; -1 while a temporary ban is in effect. |
| `lastServer` | The last server the account played on. |
| `lastactive`, `lastIP` | Written on each login. |
| `pcIp`, `hop1`…`hop4` | The address and the four hops of `PlayerTracert`. |

### `account_data`

A key/value table. The port uses the `ban_temp` key: the absolute time in Unix milliseconds until which the account is banned. The login half writes
it from `TempBan`; the account read masks the access level while it is in the future.

### `accounts_ipauth`

The address rules of an account: `login`, `ip`, `type`. The login half reads them to allow or refuse an address.

### `gameservers`

The registered game servers: `server_id`, `hexid`, `host`. The login half loads them and inserts a new row for an unknown registration.

### `characters` (game half)

Read by `MySqlCharacterStore.ListByAccount` and `CharacterLoader`; inserted by `CharacterCreation`; updated by `SaveState`.

| Column group | Columns |
|---|---|
| Identity | `charId`, `char_name`, `account_name`, `race`, `classid`, `base_class`, `sex`, `face`, `hairStyle`, `hairColor` |
| Progress | `level`, `exp`, `sp`, `vitality_points`, `nobless`, `title`, `accesslevel` |
| Vitals | `maxHp`, `curHp`, `maxMp`, `curMp`, `maxCp`, `curCp` |
| Social | `karma`, `pkkills`, `pvpkills`, `clanid`, `fame` |
| Place and time | `x`, `y`, `z`, `createDate`, `lastAccess`, `deletetime` |
| Flags the port writes as defaults | `online`, `cancraft`, `isin7sdungeon`, `clan_privs`, `wantspeace`, `newbie` |

The port does not write `online`: the reference sets it on enter and clears it on leave, and nothing in the port reads it.

### `items`

Read by `CharacterLoader` (`loc IN ('INVENTORY', 'PAPERDOLL')`), replaced by `SaveItems`; the starting equipment is inserted with the character.

| Column | Use |
|---|---|
| `owner_id` | The character. |
| `object_id` | The allocated object id. |
| `item_id` | The template. |
| `count`, `enchant_level` | The stack and the enchant level. |
| `loc`, `loc_data` | `INVENTORY` or `PAPERDOLL`, and the slot. |
| `custom_type1`, `custom_type2`, `mana_left`, `time` | Written with the reference's new-item defaults (0, 0, -1, 0). |

### `character_summons`

The stored servitor: one row per character, `ownerId`, `summonSkillId`, `curHp`, `curMp`, `time`. Written when a character leaves with a live
servitor, removed for an agent when it is loaded, and read when a client enters the world (M10a).

### `character_item_reuse_save`

The item reuse delays a character still has running (M9b): `charId`, `itemId`, `itemObjId`, `reuseDelay` (milliseconds) and `systime` (the
wall-clock end of the delay, milliseconds since the epoch). Read when the character is loaded, replaced with the delays still running when it is
saved, and removed with the character; a delay that has passed is not written.

### `account_gsdata` (second password)

The reference's game-server data table, used since M13: `account_name`, `var`, `value`, with a primary key on the first two. The port reads and
writes the `secauth_pwd` (Base64 SHA-1) and `secauth_wte` (wrong-answer count) rows.

## Tables in the schema but not used

The installer creates the whole reference schema, 116 tables. The port does not read or write the clan, siege, castle, fort, manor, auction,
Olympiad, hero, seven-signs, fishing, mail, community-board, quest, macro, henna, subclass, shortcut, skill and other `character_*` tables; each
comes with the milestone that fills it (see [PLAN.md](../PLAN.md)) or stays unused by decision. Keeping them lets the reference's own tools and a
restored copy work against the same file.

## Installer and checks

`L2.Tools.DbInstaller` has the three modes, the schema-drift report and the Kamael preflight described in [database.md](database.md):

```
dotnet run --project src/L2.Tools.DbInstaller -- install --database l2jmobiush5_cs --mode existing
dotnet run --project src/L2.Tools.DbInstaller -- check-kamael --database l2jmobiush5_cs
```

`existing` mode reports the seven indexes the reference database lacks and does not create them. The installer refuses the reference database
name `l2jmobiush5`, and the Kamael check refuses a schema that still holds Kamael class ids (123–136).

## The runtime and the database

- The login half and the game half share one connection pool in `--role both`, `MaxPoolSize` from `Database.ini`.
- The game half's character writes run on the disconnect or save path, which the ordered shutdown runs while the pool is still up
  ([hardening.md](hardening.md#ordered-stop)).
- The 23 database tests of `L2.Integration.Tests` run when `L2_TEST_MYSQL` is set and create their own throwaway schemas.
