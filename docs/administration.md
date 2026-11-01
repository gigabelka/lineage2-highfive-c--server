# Administration

This page covers M12a: the access levels, the declaration of the administrative commands, the eleven handler registries, the client packets that carry a
command, and the commands the sandbox is driven with. The reference's code is
`ref:dist/game/data/scripts/handlers/chat/commands/admin/` for the handlers, `ref:java/org/l2jmobius/gameserver/data/xml/AdminData.java` for the two
configuration files, and `ref:java/org/l2jmobius/gameserver/handler/` for the registries. M12b adds the rest of the menu's commands.

## State

M12a is in code. The client's two command packets and the two chat forms are dispatched, the access levels and 52 command rights are read from
`config/`, 18 handler classes serve those rights, and the binding test keeps the file and the handler table equal in both directions. The exit check with a
real client is not run. M12b is not started.

## The two files

`config/AccessLevels.xml` declares ten levels: `-1 Banned`, `0 User`, `10 Chat Moderator`, `20 Test GM`, `30 General GM`, `40 Support GM`, `50 Event GM`,
`60 Head GM`, `70 Admin` and `100 Master`. Each row carries the name and title colours, the level it inherits (`childAccess`), whether it is a game master,
and the permissions the reference reads: peace-zone attack, fixed resurrection, transactions, `Alt+G`, giving damage, taking aggro and gaining experience.
The schema is `data/xsd/AccessLevels.xsd`.

`config/AdminCommands.xml` declares the commands: the name (written without the prefix), a description, the level the command needs and whether the
client asks for a confirmation. The schema is `data/xsd/AdminCommands.xsd`.

**The file is trimmed to the commands the port implements.** The reference's file declares 469 rights against 892 registered command names; a command with
no right falls through its lookup, which grants it to the highest level. The port does not copy that: a command with no declared right is refused for every
level, and `AdminCommandBindingTests` fails when a handler has no right or a right has no handler. M12b adds the rights of the commands it ports.

### The access check

A command is allowed when the character's level is the command's level or inherits it through the `childAccess` chain. The shipped chain is
`100 -> 70 -> 60 -> 50 -> 40 -> 30 -> 20 -> 10 -> 0`, so a level 100 character may run a level 30 command, and a level 30 character may not run a level 100
one. A level the file does not declare is read as `User` (level 0, not a game master), and the banned level `-1` is read as `Banned`. A cycle in the chain
is not followed forever.

The `AdminData` instance keeps one immutable snapshot; `//reload admin` replaces it atomically, so a command that is running keeps the rights it was checked
with.

## The client's path

| Direction | Opcode | Packet | What the port does |
|---|---|---|---|
| client to server | `0x74` | `SendBypassBuildCmd` | the text after `//`; the port prefixes `admin_` unless it is there already |
| client to server | `0x23` | `RequestBypassToServer` | the command of an HTML link, such as `admin_spawn 20583`; a leading `-h ` is dropped |
| client to server | `0x49` | `Say2` | a line that starts with `.` is a voiced command; a line that starts with `//` is read as a command |
| server to client | `0x19` | `NpcHtmlMessage` | a menu page, a command list or a one-line answer |

The dispatcher (`Administration/AdminCommandHandler`) checks the character is a game master, finds the handler of the command's first word, checks the
access right, and calls the handler on the packet thread. Chat that is neither a voiced command nor an administrative one is not broadcast: the port has no
chat channels yet.

The commands' answers are HTML pages sent through the character's notifier (`GameClientNotifier`). The reference sends a system message for a short answer;
the port does not have the system-message packet, so a short answer is a small page. The difference is visible only in the window a GM sees.

## The eleven registries

`Handlers/HandlerRegistries.cs` holds the eleven tables of the reference:

| Registry | Key | Handlers in M12a |
|---|---|---|
| admin | the `admin_` command string | 18 classes, 52 names |
| voiced | the command without its dot | none; the ClassMaster commands come with M12b |
| user | the protocol id | none |
| bypass | the command string | none |
| chat | `ChatType` | none |
| item | the datapack's handler name | none |
| action click | the C# type of the clicked object | none |
| shift click | the C# type of the clicked object | none |
| target | `TargetType` | the 34 handlers of M6c |
| punishment | the punishment's name | none |
| community board | the command string | none |

A handler is registered under every key it names. The registry refuses two handlers under one key, so a duplicate command fails at startup rather than
silently replacing another. The target table is the M6c table, exposed here rather than rebuilt.

## The commands

The 52 names of M12a, in the grouping of the file:

| Command | Behaviour |
|---|---|
| `//admin`, `//admin1` … `//admin7` | open `main_menu.htm`, `game_menu.htm`, `effects_menu.htm`, `server_menu.htm`, `mods_menu.htm`, `char_menu.htm` or `gm_menu.htm` |
| `//help` | opens `help.htm` |
| `//commands [page]` | lists the declared rights, ten to a page, with the reference's paging buttons |
| `//html <path>`, `//loadhtml <path>` | show a page under `data/html/admin/`; both read the file, because the port has no page cache |
| `//spawn <id or name> [count]`, `//spawn_monster`, `//spawn_once` | spawn 1 to 100 NPCs at the administrator's point and instance. The sandbox has no respawn data, so all three leave the NPCs until they die or are removed. When `Sandbox.ini` names a roster, only its templates may be spawned |
| `//move_to <x> <y> <z>` | teleports the administrator to the point |
| `//teleportto <name>` | teleports the administrator to the character, and into its instance |
| `//goto <place, character or NPC>` | the reference's named places (`giran`, `aden`, `toi10` …), a character, or an NPC that is in the world |
| `//recall <name>` | moves the character to the administrator's point and instance |
| `//kill`, `//kill_monster` | kills the target, a named character, or every creature within a radius; the monster variant refuses characters |
| `//heal` | restores the target's HP and MP (and a character's CP), a named character, or every creature within a radius. A dead creature is not revived |
| `//res`, `//res_monster` | resurrects a dead character or creature with all three vitals, and sends the revive packet to a character |
| `//invul`, `//setinvul` | toggles the administrative invulnerability of the administrator or of the targeted character |
| `//add_level <n>` | adds levels to the targeted playable, clamped to the experience table |
| `//set_level <n>` | sets a character's level and its experience to that level's start, and refills its vitals |
| `//itemcreate` | opens the reference's item creation page |
| `//create_item <id> [count] [enchant]` | adds the item to the administrator's inventory; more than ten of a non-stackable item is refused |
| `//seteh` … `//setbe`, `//enchant` | set the enchant level of the worn item in one slot, or open the enchant page |
| `//target <name or id>` | sets the administrator's target to a character in the world |
| `//gm` | sets the administrator's own access level to 0 |
| `//server_shutdown <s>`, `//server_restart <s>`, `//server_abort` | schedule or cancel the stop of the host |
| `//reload admin` | reads the two XML files again; `//reload html` has nothing to do; the datapack tables are not reloadable in this build |

### Differences from the reference

- **No confirmation dialog.** The file marks some commands with `confirmDlg`; the reference sends the dialog and waits. The port's `ConfirmDlg` and its
  answer are not written, so a marked command runs at once. The right still carries the flag, and the dispatcher records at debug level that it did not ask.
- **No system message.** A short answer is a small HTML page, as above.
- **No target-selected packet.** `//target` sets the server-side target, which every targeted command reads; the client does not redraw its target frame
  until the packet is ported.
- **No GM list.** `//gm` lowers the access level and writes it with the character; there is no online GM list to remove the character from.
- **No respawn.** `//spawn_once` and `//spawn_monster` are the same command in the sandbox: there is no spawn data and no respawn task.
- **Restart stops the process.** The reference restarts its JVM. The port stops the host, and the operator or the service manager starts it again.
- **Enchant slots.** The reference's `AdminEnchant` comments use an older tablet's slot numbers and pass them to the paperdoll, so `seteh` would change the
  chest. The port binds each command to the slot its name means. The enchant functions themselves are M9b; the level is shown and saved.
- **Reload.** Only the two access files can be reloaded. The datapack tables (items, skills, NPCs) are held by objects the world keeps, and reloading them
  is not ported.
- **The spawn roster.** `Sandbox.ini` limits the templates of an administrative spawn. The bridge's `SpawnNpc` is not limited by it, because the trainer's
  roster and the bridge's use are separate.

## A sandbox session

With an account whose character has `accesslevel = 100` in the C# copy of the database:

```
//admin                         the main menu
//spawn 20583 2                  two monsters at the character's point
//kill 200                       kill everything within 200 units (the spawned monsters)
//heal                          full HP, MP and CP
//create_item 2369 1             a sword in the inventory
//setew 10                       its enchant level, if it is worn in the right hand
//move_to 82698 148638 -3473     Giran
//goto aden                     another named place
//reload admin                  read the two XML files again
```

The monsters come from the trimmed datapack (`data/stats/npcs`) and the items from `data/stats/items`; the trainer's roster is
`20583;20584;20585;20586;20587;22029;22030` in `Custom/Sandbox.ini`.

## The binding test

`tests/L2.GameServer.Tests/Administration/AdminCommandBindingTests.cs` builds the same handler table the registration builds, from the real classes and
the real configuration files, and checks:

- the set of commands the handlers serve equals the set the file declares;
- every right names a level the access file declares;
- every command has the `admin_` prefix and every right a description;
- the target registry holds the 34 handlers of M6c;
- the access file declares the ten levels.

The other tests of the same folder run each command through the real dispatcher and the real handlers against a test world, and
`tests/L2.Integration.Tests/GameServer/AdminCommandTests.cs` runs the two client packets over loopback sockets: a GM's command opens the page its handler
sends, and a character that is not a game master is answered with nothing.

## Licensing

The reference's administrative handlers, `AccessRight.java`, `AdminData.java`, `AdminCommandHandler.java` and the packet classes `SendBypassBuildCmd`,
`RequestBypassToServer` and `Say2` carry the MIT header, and the port keeps it. `AccessLevel.java`, `ChatType.java` and `NpcHtmlMessage.java` carry the GPL
header instead, as the plan's *Licensing* note records; the port takes their data schema, enumeration values and wire layout, which the files themselves
describe, and does not copy their code.

## What is not here

M12b: the rest of the menu (`AdminMenu`, `AdminEditChar`, `AdminEffects`, `AdminSkill`, `AdminBuffs`, the announcements, the punishments, the access-level
change, the zones and so on), the voiced ClassMaster commands, the pages of the dropped features, and the closing of the menu's links. M13 adds the GM audit
and the ordered shutdown coordinator that will run the scheduled stop through the persistence sequence.
