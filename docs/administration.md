# Administration

This page covers M12: the access levels, the declaration of the administrative commands, the eleven handler registries, the client packets that carry a
command, the commands the sandbox is driven with (M12a), and the rest of the menu (M12b). The reference's code is
`ref:dist/game/data/scripts/handlers/chat/commands/admin/` for the handlers, `ref:java/org/l2jmobius/gameserver/data/xml/AdminData.java` for the two
configuration files, and `ref:java/org/l2jmobius/gameserver/handler/` for the registries.

## State

M12a is in code (`af7a22a`): the client's two command packets and the two chat forms are dispatched, the access levels and the command rights are read from
`config/`, and the binding test keeps the file and the handler table equal in both directions. M12b is in code: the character tools (the information pages,
the experience and SP, the buffs and skills, the item destruction), the server and world tools (the character menu, the summon, the NPC deletion, the kick,
the GM chat, the GM speed, the online report, the server information, the access level, the zone check, the instances, the announcements and the ban), the
rewritten seven menu pages, and the voiced class master. `config/AdminCommands.xml` declares 121 commands, served by 39 handler classes and the class master's
voiced commands; the last two are M9b's `//warehouse` and `//releaseattribute`. The exit check of M12b — every page of the menu opens with no unbound command and no dead link — is `AdminMenuLinkTests`. The exit check of
M12a with a real client is not run; this machine has no client.

## The two files

`config/AccessLevels.xml` declares ten levels: `-1 Banned`, `0 User`, `10 Chat Moderator`, `20 Test GM`, `30 General GM`, `40 Support GM`, `50 Event GM`,
`60 Head GM`, `70 Admin` and `100 Master`. Each row carries the name and title colours, the level it inherits (`childAccess`), whether it is a game master,
and the permissions the reference reads: peace-zone attack, fixed resurrection, transactions, `Alt+G`, giving damage, taking aggro and gaining experience.
The schema is `data/xsd/AccessLevels.xsd`.

`config/AdminCommands.xml` declares the commands: the name (written without the prefix), a description, the level the command needs and whether the
client asks for a confirmation. The schema is `data/xsd/AdminCommands.xsd`.

**The file is trimmed to the commands the port implements.** The reference's file declares 469 rights against 892 registered command names; a command with
no right falls through its lookup, which grants it to the highest level. The port does not copy that: a command with no declared right is refused for every
level, and `AdminCommandBindingTests` fails when a handler has no right or a right has no handler.

### The access check

A command is allowed when the character's level is the command's level or inherits it through the `childAccess` chain. The shipped chain is
`100 -> 70 -> 60 -> 50 -> 40 -> 30 -> 20 -> 10 -> 0`, so a level 100 character may run a level 30 command, and a level 30 character may not run a level 100
one. A level the file does not declare is read as `User` (level 0, not a game master), and the banned level `-1` is read as `Banned`. A cycle in the chain
is not followed forever.

Only the levels 70 and 100 are game masters in the shipped file, as in the reference. The dispatcher refuses every command from a character whose level is
not a game master, so the lower administrative levels act only through the rights they are named with in another context.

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
access right, and calls the handler on the packet thread. A line that starts with a dot reaches `VoicedCommandHandler`, which finds the handler by the first
word after the dot. Chat that is neither a voiced command nor an administrative one is not broadcast: the port has no chat channels yet.

The commands' answers are HTML pages sent through the character's notifier (`GameClientNotifier`). The reference sends a system message for a short answer;
the port does not have the system-message packet, so a short answer is a small page. The difference is visible only in the window a GM sees.

## The eleven registries

`Handlers/HandlerRegistries.cs` holds the eleven tables of the reference:

| Registry | Key | Handlers |
|---|---|---|
| admin | the `admin_` command string | 36 classes, 118 names |
| voiced | the command without its dot | the class master, 3 names |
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

## The M12a commands

The 52 names of the first part, in the grouping of the file:

| Command | Behaviour |
|---|---|
| `//admin`, `//admin1` … `//admin7` | open one of the seven menus |
| `//help` | opens `help.htm` |
| `//commands [page]` | lists the declared rights, ten to a page, with the reference's paging buttons |
| `//html <path>`, `//loadhtml <path>` | show a page under `data/html/admin/`; both read the file, because the port has no page cache |
| `//spawn`, `//spawn_monster`, `//spawn_once` | spawn 1 to 100 NPCs at the administrator's point. The sandbox has no respawn data, so all three leave the NPCs until they die or are removed. When `Sandbox.ini` names a roster, only its templates may be spawned |
| `//move_to x y z`, `//teleportto name`, `//goto place`, `//recall name` | move the administrator or a character |
| `//kill`, `//kill_monster`, `//heal`, `//res`, `//res_monster` | the target, a named character, or every creature within a radius |
| `//invul`, `//setinvul` | toggles the administrative invulnerability |
| `//add_level`, `//set_level` | the level of a character |
| `//itemcreate`, `//create_item`, `//seteh` … `//setbe`, `//enchant` | the item creation page and the enchant levels |
| `//henna` | opens the henna (symbol) window; the sandbox has no symbol maker NPC |
| `//warehouse [deposit\|withdraw\|freight\|package]` | opens a storage window, or the list of the account's characters a freight package may be sent to; the sandbox has no warehouse keeper or freight keeper NPC |
| `//releaseattribute` | opens the window that releases an elemental attribute of an item; the sandbox has no merchant with the reference's bypass |
| `//target`, `//gm` | the target, and the removal of the administrator's own GM status |
| `//server_shutdown`, `//server_restart`, `//server_abort` | the scheduled stop of the host |
| `//reload admin` | reads the two XML files again |

## The M12b commands

The rest of the menu, in the grouping of the new classes:

| Command | Behaviour |
|---|---|
| `//current_player`, `//character_info [name]`, `//character_list`, `//show_characters [page]`, `//find_character text` | the information page, the list of the characters online and the search |
| `//edit_character [name]`, `//setkarma`, `//nokarma`, `//setpk`, `//setpvp`, `//settitle`, `//set_hp`, `//set_mp`, `//set_cp` | the editor page and the values it changes; they are written with the character |
| `//add_exp_sp_to_character`, `//add_exp_sp exp sp`, `//remove_exp_sp exp sp` | the experience, the SP, and the level that follows the experience |
| `//buff <skill> [level]`, `//getbuffs [name|page]`, `//getbuffs_ps`, `//stopbuff <obj id> <skill>`, `//stopallbuffs <obj id>`, `//areacancel <radius>`, `//removereuse [name]` | the effects of a creature |
| `//show_skills`, `//remove_skills [page]`, `//skill_list`, `//skill_race <race>`, `//skill_class <class> [page]`, `//skill_add_list <class> <skill> [page]`, `//add_skill`, `//remove_skill`, `//remove_all_skills`, `//give_all_skills` | the skills of a character and the browsable class trees |
| `//destroy_items`, `//destroy_all_items`, the two aliases | destroys the administrator's items, the worn ones kept or included |
| `//summon <id> [count]` | an item below 1000000, an NPC whose id is the rest above it |
| `//delete [radius]` | removes the targeted NPC or every NPC within the radius |
| `//char_manage`, `//teleport_character_to_menu`, `//recall_char_menu`, `//recall_party_menu`, `//goto_char_menu`, `//kill_menu`, `//kick_menu` | the character management page and its buttons |
| `//kick <name>`, `//kick_non_gm`, `//character_disconnect` | disconnects a character |
| `//gmchat <text>`, `//gmchat_menu`, `//gmspeed <0-10>`, `//online`, `//serverinfo` | the GM chat, the speed multiplier and the reports |
| `//announce`, `//announce_crit`, `//announce_screen` | a line to every player |
| `//ban_char [name]`, `//unban_char [name]`, `//changelvl [name] <level>` | the banned access level and the access level change |
| `//zone_check` | the zone flags and the zones at the administrator's point |
| `//createinstance [pvp]`, `//listinstances`, `//setinstance <id>`, `//destroyinstance <id>` | the dynamic instances |

The voiced commands are the class master's: `.classmaster` lists the class changes open to the character, `.setclass <class id> [option]` makes one, and
`.noblesse` makes a character of level 75 or more noble.

## The menu

The seven menu pages and the help page are the port's own: `main_menu.htm`, `char_menu.htm`, `game_menu.htm`, `effects_menu.htm`, `mods_menu.htm`,
`server_menu.htm`, `gm_menu.htm` and `help.htm`. They point only to commands the port serves, and a page that would show a feature the port does not have says
so instead of linking it. The reference's other `html/admin` pages are still in the datapack for the commands that read them (`charinfo.htm`,
`charedit.htm`, `charlist.htm`, `charfind.htm`, `charmanage.htm`, `expsp.htm`, `charskills*.htm`, `getbuff_skills.htm`, `serverinfo.htm`, `zone.htm`,
`help/commands.htm`), but they are not reachable from a menu unless a command serves them.

`AdminMenuLinkTests` reads every page the menu opens and every link it holds. A link whose command has no handler, or whose `admin_html` path does not
exist, fails the test; that is the M12b exit check. The test does not follow a command that a handler would send a page for, so a new page added behind a
command needs a line in its `MenuPages` list.

## The class master

`config/ClassMaster.xml` is read by `Administration/ClassMasterData`, following the reference's script: the `classChangeEnabled` switch, the options, the
categories of characters each option applies to, the items a change costs and gives, and the `<setNoble/>` and `<setHero/>` rewards under `<rewards>`. The
shipped file has the class change disabled and no option, so a fresh sandbox refuses `.setclass` until an operator enables it.

`ClassMasterCommands` reimplements the script's `setclass` and `setnoble` events as the voiced commands. A character may become a class of its own race that
descends from its current class, through the parent chain of `PlayerClasses`; the reference's level gates are kept: level 20 to a second class group, level 40
to a third (or a first-to-second skip), level 76 to a fourth. The conditions are spent, the rewards are given, the class and the base class become the new
class, the datapack template of the new class replaces the base values, and the skills the new class opens at the character's level are learned. The class,
the base class and the noble flag are written with the character.

Two differences are recorded: the reference's hero status is not ported, so an option that grants it reports that only the rest was applied; and the
reference learns the new class's skills only when its automatic learning is on, while the port learns them always.

## Differences from the reference

- **No confirmation dialog.** The file marks some commands with `confirmDlg`; the reference sends the dialog and waits. The port's `ConfirmDlg` and its
  answer are not written, so a marked command runs at once. The right still carries the flag, and the dispatcher records at debug level that it did not ask.
- **No system message and no chat packet.** A short answer is a small HTML page. A GM chat line and an announcement reach each player as that page, and a
  screen announcement cannot be put in the middle of the screen.
- **No target-selected packet.** `//target` sets the server-side target, which every targeted command reads; the client does not redraw its target frame
  until the packet is ported.
- **No respawn.** `//spawn_once` and `//spawn_monster` are the same command in the sandbox: there is no spawn data and no respawn task. `//delete` therefore
  removes the object and no spawn record.
- **Restart stops the process.** The reference restarts its JVM. The port stops the host, and the operator or the service manager starts it again.
- **Enchant slots.** The reference's `AdminEnchant` comments use an older tablet's slot numbers and pass them to the paperdoll, so `seteh` would change the
  chest. The port binds each command to the slot its name means. The enchant functions of M9b read the level when a statistic is calculated, and the +4
  skill follows the level here as it does on an enchant.
- **Reload.** Only the two access files can be reloaded. The datapack tables (items, skills, NPCs) are held by objects the world keeps, and reloading them
  is not ported.
- **The spawn roster.** `Sandbox.ini` limits the templates of an administrative spawn. The bridge's `SpawnNpc` is not limited by it, because the trainer's
  roster and the bridge's use are separate.
- **The character editor is smaller.** It shows and changes the karma, the PK and PVP counts, the title, the three vitals, the experience and SP, the
  level, the buffs, the skills and the access level. The name, the sex, the name and title colours, the class through `//setclass`, the recommendations, the
  fame, the account and IP searches and the hardware id of the reference are not served: the port has no store call for a rename, no appearance colours, no
  fame or recommendation model and no connection address in the character. The class change is the class master's.
- **The buff pages list the skill, not the icon.** The page keeps the reference's two buttons (active and passive), but the row is the skill's name, level and
  id, because the client's buff window and the icon packet are not ported.
- **The item destruction is the administrator's own.** As in the reference, `//destroy_items` acts on the administrator's inventory; there is no
  "destroy the target's items" variant.
- **The summon is delegated.** `//summon` runs the item or the spawn command, as the reference does, so the access right, the roster and the messages are
  those of the command it names.
- **The kick closes the connection.** The reference sends `LeaveWorld`; the port asks the notifier to disconnect, which takes the character out of the world,
  saves it, and leaves the client at the login screen. A character that no client drives, such as a bridge agent, has no notifier and cannot be kicked.
- **The GM speed is a multiplier on the movement speed.** The reference sets a multiplier on the statistics and broadcasts the character's info; the port
  multiplies `MoveSpeed` and sends the character's info. Zero puts the multiplier back to one.
- **The reports are pages.** `//online` and `//serverinfo` build one page each; the reference sends a line per count. The offline trade and the distinct IP
  addresses say `not tracked`, and the memory and threads are the .NET ones rather than the JVM's.
- **The zone check does not draw.** The flags and the list of zones whose shape holds the point are shown; the debug items and the map and geo region lines
  are not.
- **The instances have no templates.** `//createinstance` takes `pvp`, `0` or `1` and lets the manager allocate the next dynamic id from 300000; the exit is
  the administrator's point. The reference's `//createinstance <id> <templateId>` needs the instance templates the port does not have.
- **The ban is the access level.** `//ban_char` sets the banned level, -1, and disconnects; `//unban_char` puts the level back to 0. The reference's
  punishment table (the reason, the expiry, the account, the hardware-id and the chat bans, the jail) is not ported. `//changelvl` changes a character that
  is online; the reference also writes the access level of an offline one.
- **The experience commands move the level, not the skills.** `//add_exp_sp` and `//remove_exp_sp` raise or lower the level with the experience; the
  reference's `addExpAndSp` also learns the skills the new level opens when the configuration asks for it.
- **The announcements management is not served.** The reference's `//announces` manages a database table with delayed and repeated announcements; the port
  serves the immediate `//announce`, `//announce_crit` and `//announce_screen` only.

## A sandbox session

With an account whose character has `accesslevel = 100` in the C# copy of the database:

```
//admin                         the main menu
//spawn 20583 2                  two monsters at the character's point
//kill 200                       kill everything within 200 units (the spawned monsters)
//heal                          full HP, MP and CP
//create_item 2369 1             a sword in the inventory
//setew 10                       its enchant level, if it is worn in the right hand
//henna                         the symbol window (a first-profession character has the slots)
//warehouse deposit            the private warehouse's deposit window
//warehouse package            the account's characters a freight package may be sent to
//releaseattribute             the window that releases an elemental attribute
//move_to 82698 148638 -3473     Giran
//goto aden                     another named place
//current_player                the information page of the administrator
//character_list                the characters online
//find_character Adm             the characters whose name holds "Adm"
//buff <skill id> 1              one buff on the target
//getbuffs                      the effects of the target
//changelvl 70                   the target becomes an Admin
//createinstance pvp            a dynamic PvP instance at this point
//listinstances                 its id
//serverinfo                    the server page
//reload admin                  read the two XML files again
```

The monsters come from the trimmed datapack (`data/stats/npcs`) and the items from `data/stats/items`; the trainer's roster is
`20583;20584;20585;20586;20587;22029;22030` in `Custom/Sandbox.ini`.

## The binding and link tests

`tests/L2.GameServer.Tests/Administration/AdminCommandBindingTests.cs` builds the same handler table the registration builds, from the real classes and
the real configuration files, and checks:

- the set of commands the handlers serve equals the set the file declares;
- every right names a level the access file declares;
- every command has the `admin_` prefix and every right a description;
- the target registry holds the 34 handlers of M6c;
- the access file declares the ten levels.

`AdminMenuLinkTests` walks the seven menu pages, the help page and the command list: every page exists, every link names a registered handler, and an
`admin_html` link names a page that exists.

The other tests of the same folder run the commands through the real dispatcher and the real handlers against a test world: the sandbox set, the character
tools, the server and world tools, and the class master (with a temporary `ClassMaster.xml`). The integration test
`tests/L2.Integration.Tests/GameServer/AdminCommandTests.cs` runs the two client packets over loopback sockets: a GM's command opens the page its handler
sends, and a character that is not a game master is answered with nothing.

## Licensing

The reference's administrative handlers, `AccessRight.java`, `AdminData.java`, `AdminCommandHandler.java` and the packet classes `SendBypassBuildCmd`,
`RequestBypassToServer` and `Say2` carry the MIT header, and the port keeps it. `AccessLevel.java`, `ChatType.java` and `NpcHtmlMessage.java` carry the GPL
header instead, as the plan's *Licensing* note records; the port takes their data schema, enumeration values and wire layout, which the files themselves
describe, and does not copy their code.

Four more reference handlers behind M12b carry the GNU General Public License header: `AdminSummon.java`, `AdminGmSpeed.java`, `AdminServerInfo.java` and
`AdminInstance.java`. The port's `AdminSummon`, `AdminGmSpeed`, `AdminServerInfo` and `AdminInstance` take their command names and behaviour, which the
command tables and the reference's own comments describe, and no code; the licensing decision remains open with the other GPL-marked files (see
`PLAN.md`, *Licensing*). The class master script and `AdminEditChar`, `AdminBuffs`, `AdminSkill`, `AdminMenu`, `AdminKick`, `AdminDisconnect`, `AdminOnline`,
`AdminChangeAccessLevel`, `AdminZone`, `AdminAnnouncements`, `AdminPunishment`, `AdminExpSp`, `AdminDestroyItems` and `AdminDelete` are MIT.

## What is not here

The reference's `AdminEffects` and its social, sound, sky and invisibility commands, `AdminDebug`, `AdminFightCalculator`, `AdminMessages`, `AdminHide`,
`AdminRide`, the announcements table and the punishment table are not served by this port. Each needs something the port does not have: the visual effect,
social and sound packets (`AdminEffects`), the packet-debug facility and the geodata (`AdminDebug`, M13), the fight simulation (`AdminFightCalculator`), the
system-message packet (`AdminMessages`), the visibility filter (`AdminHide`), the transformations and the mount model (`AdminRide`), the announcements table
and its scheduler, and the punishment table. Their pages are not linked from the menu. The features the plan drops with their data — the shop, the augment,
the transformations, the sieges, the territory war, the manor, Gracia, Hellbound, the seven signs, the quests and the pathnodes — are absent with their
commands and pages. M13 adds the GM audit and the ordered shutdown coordinator that will run the scheduled stop through the persistence sequence.
