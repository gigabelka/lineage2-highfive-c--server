# Overview

The C# port of the L2J Mobius CT 2.6 High Five server, built to run the reference Python trainer unchanged.
The full plan, with its decisions and exit criteria, is [PLAN.md](../PLAN.md). This page holds the current
status and the size estimates the plan asks for.

## Status

| Milestone | State |
|---|---|
| M0 Foundation | Done in code. Documentation written. CI not yet run on GitHub. |
| M1 Crypto and network | Done in code on branch `m1-crypto-network`, pushed to origin. Tests green, including the database tests on MariaDB 10.4.32. Documentation written. One exit point is partly met: the hash format is checked on the real rows, the value cannot be checked without a password (see below). |
| M2 Login server and link | Done in code on branch `m2-login-link`, which starts from `m1-crypto-network`. Tests green with MariaDB 10.4.32, and the two halves checked as two processes (see below). Documentation written. Not checked with a real client: there is none on this machine. |
| M3 Game bootstrap, world, instances, game time, movement | M3a to M3c done in code on branch `m3-game-world`, which starts from `m2-login-link`. Tests green with MariaDB 10.4.32. Documentation written for those parts. M3d is partly done: the client listener, the protocol check, the play request to the login half and the dispatch table with its ignored-packet rule are in code (see [game-network-protocol.md](game-network-protocol.md)). The trimmed datapack is in `data/`, tracked in commit `e099a85` (see [datapack-trim.md](datapack-trim.md)). The character list, its selection, its deletion and the character creation (parts 2 and 3 below) are in code, and so are the enter-world sequence, the minimal item layer and the death with the village restart, and the walk (part 4 below), and so are the return to the selection and the kick from the login half (part 5 below). Their SQL has not run against a database. The real-client check is not run. |
| M3e Visibility | In progress on `m3-game-world`. The packets that show a character, an NPC or a servitor (`CharInfo`, `NpcInfo`, `PetInfo`, `SummonInfo`), remove them (`DeleteObject`), and send the walk and its stop (`MoveToLocation`, `StopMove`) to the characters that see them, through the 27 regions and the instance filter. The click and the target (`Action`, `RequestTargetCanceld`, `MyTargetSelected`, `TargetSelected`, `TargetUnselected`, `StatusUpdate` of the target's HP) are in code too. So are the items on the ground: a monster's death drop laid near the corpse or given to the killer when the automatic looting is on, `SpawnItem`, `DropItem` and `GetItem`, the click-pickup that walks the character to the item, and the removal by `AutoDestroyDroppedItemAfter`; the port's `config/Rates.ini` now sets `DisableMonsterDrops = False` (see [visibility.md](visibility.md)). The attack packets are in code too: `Attack` with the decided hit, sent to the attacker and to the characters that see it when the attack starts, and `AutoAttackStart`/`AutoAttackStop` when the first blow lands and when the intelligence leaves the attack or the creature dies (see [visibility.md](visibility.md#a-swing)). Not yet: the second hit of a dual, fist or pole attack, the reference's 15-second stance task, the skill packets, the pets, and the real-client check. |
| M4 Datapack loaders | M4a and M4b are committed on `m3-game-world` (the XML reader and its schema check in `fecfa24`, the dialect, the documents and the registries in `533c42f`). The exit criterion is tested by `DatapackRegistryTests`, which runs against the trimmed datapack (see [data-layer.md](data-layer.md)). |
| M5 Stats and combat | Done and committed on branch `m3-game-world` (`70d74bd`). The 127 statistics, the calculators and the curves, the regeneration, the damage, the hit, the shield, the effects and the attack flow are in code; the casting, the effect list, the paperdoll and the sieges are not (see [combat-and-formulas.md](combat-and-formulas.md)). The formulas are tested, and the real-client check is not run. |
| M6a Skills core | Committed on branch `m3-game-world` (`f42eecd`). The skill model, the enumerations, the catalogue of the 165 handlers, the effect base and the effect list (stacking, limits, timers, flags) are in code; casting, the targets, the effect handlers, the conditions and the packets are not (see [skills-effects-conditions.md](skills-effects-conditions.md)). |
| M6b Party | Committed on branch `m3-game-world` (`4da68af`). The `Party` object (members, leader, dispersal, notices), the loot rules and the vote on them, the choice of the looter, the split of the adena and of the experience with the bonus and the cutoffs, and the `PARTY` affect scope are in code; the packets, the requests, the inventory, the experience and the level-up are not (see [party.md](party.md)). |
| M6c Target handlers | Committed on branch `m3-game-world` (`6508301`). The 34 target handlers, `Skill.GetTargetList` and the checks they share (the area, the PvP and the party and clan relations) are in code; the zones are not (see [skills-effects-conditions.md](skills-effects-conditions.md)). |
| M6d Effect handlers, first to third waves | The first wave (19 handlers: buffs, heals, damage, holds, the dispel and the resurrection offer) is committed on `m3-game-world` (`b52fd44`), with the casting from its start to its landing and the four conditions the trainers' skills need. The second wave (27 handlers: the restores over time and by percentage, the damage variants, the flags, the maximum HP and CP, the attack trait, the lethal strike and two dispels) is committed (`5345259`). The third wave (7 handlers: the cancel of a slot, the cloak, the immobilised state and the four triggers, with the notices of the attack path and the skill table) is committed (`c38d533`). The M7 wave (the four handlers of the aggro and the corpse: `GetAgro`, `TargetMe`, `DeleteHate` and `ConsumeBody`) is in M7. 57 of the 165 handlers are in; the other 108 are stubs until their waves, and the hate effects not yet written, the servitor, the item and the teleport effects wait for M9a and M10a (see [skills-effects-conditions.md](skills-effects-conditions.md)). |
| M7 Mobs, guards, sandbox spawning, zones | Committed on `m3-game-world` (`40fd526` for the zones, `cdaaf9b` for the rest). The zones (the shapes, the loader of the 1,727 datapack zones, the flags, the peace rule, the damage and effect zones, the boss lair) are in [zones.md](zones.md). The intelligence of a monster (idle, active and attack, the hate list, the clan's help, the return to the spawn, the drop and the corpse), the monster classes, the sandbox spawn and the four aggro and corpse effects are in [ai-and-sandbox.md](ai-and-sandbox.md). The drop's item objects are now in M3e (see [visibility.md](visibility.md#items-on-the-ground)). Not done: the real-client check, the admin commands (M12) and the experience of a kill. The smoke test of M10a found that a monster's thinking could fail when an attack landed on it at the same moment, because the hate list was read and written on different threads; the list is locked now (see [ai-and-sandbox.md](ai-and-sandbox.md)). |
| M8 Bridge contract minimum | Committed on `m3-game-world` (`cdaaf9b`). The gRPC service (`L2.GameServer.Rl`, serving `proto/l2env.proto` on loopback, `127.0.0.1:50051` by default) carries out all eleven calls and six of the seven action cases; `EquipItem` is the one declared unsupported (M9a). The agents, the episodes, the observations and the event log are in [grpc-training-bridge.md](grpc-training-bridge.md). The M8 exit criterion runs through gRPC in `BridgeEpisodeTests` and passes. Found in M8 and fixed there: no physical hit ever landed in the running server, because nothing called `AttackFlow.Tick`; the `HitTaskManager` now calls it each tick (see [combat-and-formulas.md](combat-and-formulas.md)). The trainer's `smoke_test` has run against it since M10a (see that row), and the real-client check is not run. |
| M9a Items and equipment, contract minimum | Committed on `m3-game-world` (`cdaaf9b`). The item templates from the datapack, the inventory and the paperdoll rules (the slots, the two-handed weapon, the shield, the full armour, the rings and the earrings), the stat functions of a worn item, the weight and the grade penalties (the datapack skills 4270, 6209 and 6213, applied as passives), the armour sets, the six shot handlers (the fishing shot refused), the arrows and the bolts, and the persistence of the items. The bridge carries the item grants, the equip action and the items of the observation. The page is [items-enchant-henna.md](items-enchant-henna.md). Not done: the enchant functions and skills (M9b), and the client check. |
| M10a Servitors | Committed on `m3-game-world` (`a45bf88`). Summon Kat the Cat through its skill's `Summon` effect, the reagent spent when the cast starts, the servitor with its life time, its interval item, its death and decay, its follow and its commanded attack, the summon task, the stored row in `character_summons` (saved when the character leaves, dropped for an agent), the bridge's servitor fields, the reagent top-up and the class learning that takes the trainers' skills. The trainer's `python -m human.smoke_test` runs unchanged against the server and kills monsters (the plan's exit criterion), with Python 3.12 in a venv outside both repositories. The real-client check is not run. See [pets-and-summons.md](pets-and-summons.md). |
| M11 Full bridge contract and trainer parity | Done in code on `m3-game-world` and checked against the Java oracle. The bridge classes of M8 to M10a and the behaviours of `ref:rl/TRAINING.md` §2.8 are checked in [bridge-porting-notes.md](bridge-porting-notes.md); the queued cast, the `using kind` conditions and the regeneration of every creature (`RegenerationTaskManager`) are in code. The parity harness is `tools/parity/`: the exact scene passes 68 checks, and the statistical scene over 100 fights passes (damage per hit 1.88 % apart, ticks to kill within twice the standard error of the difference). The runs found and fixed four defects: class passives were learned but not applied, NPC template passives were not applied, a stat function with a condition failed to build, and the bridge handed items out after the class skills. The death penalty, the experience loss and the drops are out of scope by decision, so no per-character on-event flag is written; the status update reaches the characters that have selected the creature (M3e). |
| M12a Administration | In code on `m3-game-world` (`af7a22a`). The 10 access levels, the eleven handler registries, the client packets `SendBypassBuildCmd`, `RequestBypassToServer` and `Say2`, the HTML reply, and the 18 command classes of the sandbox session (spawn, kill, heal, res, invul, level, items, enchant, teleport, goto, recall, target, gm, shutdown, reload) are written. The binding test keeps the file and the handler table equal. The real-client check is not run. See [administration.md](administration.md). |
| M12b Administration, the rest | In code on `m3-game-world`. The character tools (the information pages, the experience and SP, the buffs, the skills, the item destruction), the server and world tools (the character menu, the summon, the NPC deletion, the kick, the GM chat, the GM speed, the online report, the server information, the access level, the zone check, the instances, the announcements, the ban), the rewritten seven menu pages and the voiced class master (`.classmaster`, `.setclass`, `.noblesse`, `config/ClassMaster.xml`) are written; `config/AdminCommands.xml` declares 118 commands. The class, base class and noble flag are saved with the character. `AdminMenuLinkTests` checks that every menu page opens and every link is served. The commands that need an unported system (the visual effects, the debug menu, the fight calculator, the system-message commands, the visibility, the ride, the announcements and punishment tables) wait, with their reasons, in [administration.md](administration.md). The real-client check is not run. |
| M13 Hardening and release | In code on `m3-game-world`. The flood protectors (`FloodProtector.ini`, the reference's fifteen settings and four punishments), the second password (`config/SecondaryAuth.xml`, `account_gsdata`, the six extended packets and the link's `TempBan`), the packet-debug switches of `Development.ini`, the GM audit, the ordered stop (bridge, then the clients and their save) and the start-up report are written; so are the five appendices, the glossary and the root `README.md`. The ignored-opcode list of the exit criterion is empty, because no real client session was run. The real-client check also cannot yet show a monster or another character, because the port has no packets that show other objects (see PLAN.md, after M13). See [hardening.md](hardening.md). |
| M9b Enchanting, hennas, warehouse | In progress on `m3-game-world`. The enchant functions of a worn item (the attack and the magic attack, the two defences and the enchant HP), the +4 skill, the datapack's scroll, support-item and chance tables, the enchant process with its four outcomes, and the client's path to it (`UseItem`, the `EnchantScrolls` handler, `ChooseInventoryItem`, the extended target and support packets, `RequestEnchantItem`, `EnchantResult` and `InventoryUpdate`) are in code and tested. So are the hennas: the 180 entries with their attributes and fees, the reference's slots, the attribute function with the five-point cap, the six client packets with their five answers, `HennaInfo` at enter world, `character_hennas` persistence and the `//henna` window. The item handlers of the milestone are in code too: the conditions of a carried item, the item skills (`ItemSkills`/`ItemSkillsTemplate`/`Elixir`), the extractable items with `RateExtractable`, and the `Restoration`/`RestorationRandom` effects. The private warehouse, the freight and the refund containers are in code: the shared transfer rules, the places of each container, the deposit and withdrawal packets (`0x3B`/`0x3C` and `0x41`/`0x42`), the `warehouse` and `freight` rows of the item table, and the `//warehouse` command that opens the windows. The freight package is in code too: the account's other characters (`PackageToList`), the items that may be sent (`RequestPackageSendableItemList`/`PackageSendableList`), the package itself (`RequestPackageSend`) with the `FreightPrice` fee and the rows of an offline recipient, opened by `//warehouse package`. The calculator and the dice are handlers as well: `ShowCalculator` (`0xE2`) and `Dice` (`0xDA`), with the dice throw guarded by the `RollDice` flood protector. The reuse delay of an item is in code too: the stamps of a used item and of its shared group, the refusal with the time left, `ExUseSharedGroupItem` (`0xFE 0x4A`) and the `character_item_reuse_save` rows. The elemental attributes are in code: the 30 stone, ore, crystal, jewel and energy items, the attributes on the item instance and their power and resistance functions, the real element fields of the item entry and `UserInfo`, the `EnchantAttribute` handler, `RequestExEnchantItemAttribute` with `AttributeEnchant`, the cancel packet and the `item_elementals` rows; the release of an attribute is in code as well (`ElementalRelease`, `ExShowBaseAttributeCancelWindow`, `RequestExRemoveItemAttribute`, `ExBaseAttributeCancelResult`, opened by `//releaseattribute`). The armour sets are complete too: `ArmorSetRules` reads the ordinary, shield and `enchant6skill` skills and the `str`/`dex`/`con`/`int`/`wit`/`men` bonuses, the shield is not a part of the completeness check (the reference's `containAll` does not read it), `Stats.ArmorSetFunc` adds the attribute bonuses of the worn chest's set, and an enchant that changes while the item is worn refreshes the set's skills. Not done: the clan warehouse, the refund's merchant, the enchant options (they name the augmentation option pool the trim drops), the skill enchant (it waits for its own packets) and the remaining item handlers (`Book`, `SummonItems`, `PetFood`, and those of unported systems). The client skill layer is in code: the learned skills of `character_skills`, the automatic class-tree reward at load, `AutoLearnSkills`, and `SkillList` (`0x5F`) at enter world and after a skill changes (see [game-network-protocol.md](game-network-protocol.md#enter-world)). The real-client check is not run (see [items-enchant-henna.md](items-enchant-henna.md)). |
| M10b, O1, O2 | Not started. M10b is deferred by decision. |

M12b was checked with MariaDB 10.4.32: `dotnet build L2.sln -warnaserror` is clean; the solution passes 1,337 tests, 0 failed (900 in
`L2.GameServer.Tests`, 174 in `L2.Integration.Tests`, 143 in `L2.Commons.Tests`, 74 in `L2.Network.Tests`, 40 in `L2.LoginServer.Tests` and 6 in
`L2.GameServer.Rl.Tests`). The host starts, loads the 10 access levels and 118 command rights, binds the game listener and the bridge, and stops cleanly. The
trainer's `python -m human.smoke_test` runs unchanged against it (exit 0, `world_objects=19`, `agents=4`, `tracked_npcs=15`, cleaned up). The real-client
check of the administration is not run.

M13 was checked with MariaDB 10.4.32: `dotnet build L2.sln -warnaserror` is clean; the solution passes 1,542 tests, 0 failed (1,077 in
`L2.GameServer.Tests`, 202 in `L2.Integration.Tests`, 143 in `L2.Commons.Tests`, 74 in `L2.Network.Tests`, 40 in `L2.LoginServer.Tests` and 6 in
`L2.GameServer.Rl.Tests`). The host starts both halves, the link, the listener and the bridge, writes the start-up report, and stops through the two
ordered phases; its output is in [hardening.md](hardening.md#tests-and-checks). The trainer's `python -m human.smoke_test` runs unchanged after the
change (exit 0, `world_objects=19`, `agents=4`, `tracked_npcs=15`, cleaned up). No real client session was run, so the ignored-opcode half of the
exit criterion stays open, and no shutdown under client or trainer load was measured.

M11 was checked with MariaDB 10.4.32: `dotnet build L2.sln -warnaserror` is clean and the solution passes 1,370 tests, 0 failed (932 in
`L2.GameServer.Tests`, 175 in `L2.Integration.Tests`, 143 in `L2.Commons.Tests`, 74 in `L2.Network.Tests`, 40 in `L2.LoginServer.Tests` and 6 in
`L2.GameServer.Rl.Tests`). The trainer's `python -m human.smoke_test`, `python -m human.arena_loop` (15 kills in 3.1 minutes, `world_objects=5`,
`agents=4`, `tracked_npcs=1`, cleaned up) and `python -m human.train_ppo --iterations 1` (batch filled, then `agents=0`, `tracked_npcs=0`,
`world_objects=0`) all ran against the port without a Python-side change; the runs used new name prefixes because the restored database copy holds
characters of earlier experiments under the trainer's default ones. The runs found three parity defects, fixed here: `Creature.ReduceCurrentHp` did not
return for a dead creature and did not clamp the HP at zero, so a second blow on a corpse pushed its HP negative and the trainer read a negative HP
ratio; a newly created agent whose granted items raise its maximum started below full vitals, where the reference hands the items out before it raises
the level; and the character save wrote no maximum HP, MP or CP, so the row kept the level-1 maximum after the bridge raised the character. A host run
with `--run-seconds 45` under a live `arena_loop` stopped through its two ordered phases in 69 ms (the bridge, then the clients with their save) and the
agents' rows were written with their place, vitals, items and real maxima.

M9b is in progress and was checked with MariaDB 10.4.32: `dotnet build L2.sln -warnaserror` is clean and the solution passes 1,538 tests, 0 failed
(1,073 in `L2.GameServer.Tests`, 202 in `L2.Integration.Tests`, 143 in `L2.Commons.Tests`, 74 in `L2.Network.Tests`, 40 in `L2.LoginServer.Tests` and 6 in
`L2.GameServer.Rl.Tests`); without `L2_TEST_MYSQL` the 27 database tests skip and 1,511 pass. The first part's tests cover the enchant HP table, the item loader's
enchant HP function and its magic-weapon and +4-skill fields, the enchant function rates, the chance tables of the trimmed datapack, and the four
outcomes of `EnchantEngine` (a success, a safe failure, a blessed failure and the destruction of the item, with the support item's bonus and the grade
refusal). The client's path is covered by `EnchantAttemptTests` (the reference's checks and the spending of the scroll and the support item) and
`EnchantScrollsHandlerTests`, and by `EnchantClientTests`, which drives the four packets over loopback sockets against a small datapack with a D-grade
sword and its scroll. The henna part is covered by `HennasTests` (the trimmed file's 180 entries), `PlayerHennasTests` (the slots, the five-point cap
and the attribute function) and `HennaClientTests` (a draw and a removal over loopback sockets, their inventory changes, the attributes in `UserInfo`
and `HennaInfo`, and the `character_hennas` save). The item handlers are covered by `ItemConditionsTests` (the player checks the item data uses),
`ItemSkillsHandlerTests` (a potion's heal and the spending, the refusal of a stub effect and of a missing skill), `ExtractableItemsHandlerTests`
(the roll, the rate, the non-stackable split and the 80-per-cent refusal), `ItemEffectTests` (the two restorations), `CalculatorHandlerTests` and
`RollingDiceHandlerTests` (the calculator's packet, the roll, the flood refusal and the witnesses) and `UseItemClientTests` (a potion, a
race-restricted potion, the calculator and the dice over loopback sockets, with the inventory change and the refusal). The elemental attributes are covered by
`ElementalItemsTests` (the shipped table, the item's values and the statistics of a worn item), `AttributeEnchantTests` (the power of each kind, the
opposite element of an armour, the three attributes, the cap and the roll), the two elemental cases of `CharacterLoaderSaveTests`, the case of
`MySqlCharacterStoreTests` and `AttributeEnchantClientTests` (the stone, the choice, the attempt and the cancel over loopback sockets). The freight package
and the attribute release are covered by `FreightClientTests` (the recipient list, the sendable items, the package with its fee and the recipient's rows,
the refusal of a non-freightable item and of a character of another account) and `AttributeReleaseClientTests` (the window's price, the release with its
charge, and the refusal of an absent attribute or of an unpaid one), and the release's price and the removal of a worn attribute's statistic by
`ElementalReleaseTests`. The armour sets are covered by `ArmorSetRulesTests` (the completeness without the shield, the three kinds of skill, the attribute
bonuses and the +6 check) and `ArmorSetBonusTests` (the attribute bonus and its removal with the chest, the shield skill only with the shield, and the +6
skill given and taken away while worn), and the bridge's `BridgeItemTests` checks the set's skills over gRPC. The client skill layer is covered by
`SkillLearningTests` (the restored skills, the automatic reward, `AutoLearnSkills`, and the save that leaves the temporary skills out), the loopback
`SkillClientTests` (the `SkillList` of an entering character and the save of its learned skills) and the skills case of `MySqlCharacterStoreTests`.
The trainer's `smoke_test` was run against the change with a new name prefix and kills monsters before the tick budget ends (4 deaths seen); the same run
against the previous commit gives the same 4 in this environment, so the outcome is the harness's, not the change. No real-client check was run.

M11's parity check was run against the Java oracle with MariaDB 10.4.32 on the current tree: `dotnet build L2.sln -warnaserror` is clean and the
solution passes 1,542 tests, 0 failed (1,077 in `L2.GameServer.Tests`, 202 in `L2.Integration.Tests`, 143 in `L2.Commons.Tests`, 74 in
`L2.Network.Tests`, 40 in `L2.LoginServer.Tests` and 6 in `L2.GameServer.Rl.Tests`). The harness is `tools/parity/`; the oracle runs on its own copy
of the database and the deployed tree, so the reference database is never written. The exact scene passes 68 checks. The statistical scene over 100
fights passes: damage per hit Java 206.78 ± 68.67 against C# 202.89 ± 65.39 (1.88 %, inside the plan's 2 %), and ticks to kill 33.10 ± 6.22 against
33.96 ± 6.70 (below twice the standard error of the difference, with overlapping sigma bands). The runs found and fixed four defects: a
class-learned passive was known but not applied, an NPC template's `skillList` was not applied, a stat function with a condition failed to build, and
the bridge handed the requested items out after the class skills. Applying the passives also corrected the summon bridge tests: a mage with no robe
has Spellcraft's half casting speed, so the 15-second summon cast takes about 28.7 seconds, as in the reference, and the tests now wait 32 seconds.
The real-client check is still not run.

M1 delivers: the Blowfish engine with the protocol's word order; the checksum and the XOR pass; the login cipher with its
static and session phases; the game cipher with its rolling counter; the modulus scramble and raw RSA without padding; the
password hash; and the transport. The transport is a listener, a client with a read loop and a write loop, frames, a packet
executor that keeps each client's packets in order, backpressure per client, the drop rule and the close rules. The host reads
`Network.ini` for the role but does not start a listener yet; that is M2. Tests: 119 in `L2.Commons.Tests`, 63 in
`L2.Network.Tests`, and 34 in `L2.Integration.Tests`, of which 13 skip without a database. All 216 pass with the database
running (MariaDB 10.4.32, XAMPP), and the database tests leave only `l2jmobiush5` and `l2jmobiush5_cs` behind.

Exit check for SHA-1+Base64: the plan asks for it to be verified against a real row of `accounts`. A stored row holds only the
hash, so a value check needs a known password. `AccountPasswordTests` reads `l2jmobiush5_cs.accounts` with SELECT and checks the
format of each row. The copy holds 2 rows, and both are 28-character Base64 values. The value of those hashes is not checked,
because no password for them is known.

M2 delivers: the login half with its client connection (the four client packets, the eight server packets, the checks in the
reference's order, the server list, the play request, the sessions and the purge, the bans); the link between the halves
(the framing, the RSA key exchange, the registration, the runtime packets in both directions, the reconnect); the registry of
game servers with `servername.xml`; the host's start-up of the two halves, with `--role login`, `--role game` and `--role both`;
and the identity file `hexid.txt`.

The tests that run without a database cover the login checks, the registry, the subnets and the bans, the link's framing
against bytes that the reference's `NewCrypt` produced for the same input, and the login end to end on loopback sockets: the
client logs in, sees a server that a game server linked, and gets play permission; a server nobody linked refuses the client;
a wrong password gets `LoginFail`; a game server that restarts registers again with its id. With MariaDB the SQL of the account
and game server tables runs against a temporary schema.

Checked as two processes on `l2jmobiush5_cs`: the login half starts and keeps running, the game half registers as server 2
(`Sieghardt`) with the seeded row, shuts down, and registers again while the login half stays up. The game half retries with
growing waits when the login half is not up; the attempts are logged.

M3a to M3c deliver: the region grid (2048 × 2048 × 2000 units, 27 neighbours, activation with the reference's 1 s and 90 s timers); the
world registry with spawn, decay, visibility and the instance filter; the instance manager with ids from 300000, teleport and destruction
with eviction; the in-game clock (100 ms ticks, four real hours per in-game day); straight-line movement with arrival, offset, heading,
stop and the ground rule; and the decision on a position the client reports, as a pure function. The host runs the world step before the
link, and `--role both` against the C# copy of the database starts, registers the game server as before, and stops cleanly.

M3 adds 79 tests to `L2.GameServer.Tests`, which now holds 81; the whole solution runs 368 with the database. Each part is
described in [world-model.md](world-model.md), [instances.md](instances.md), [game-time.md](game-time.md), [movement.md](movement.md) and
[bootstrap.md](bootstrap.md).

M3d's first part delivers the client side of the game half: the listener on port 7777, the key packet answering `ProtocolVersion` for the
revisions in `AllowedProtocolRevisions`, the play request sent to the login half, the answer that moves the client to Authenticated or closes
it with `LoginFail`, the release of an account when its client leaves, and the table that ignores unknown packets and logs each once. The
protocol is in [game-network-protocol.md](game-network-protocol.md). It adds 4 tests to `L2.GameServer.Tests`, which now holds 85, and 14 to
`L2.Integration.Tests`, which run over loopback sockets. Without the database the solution passes 368 tests (85 in `L2.GameServer.Tests`, 40 in
`L2.LoginServer.Tests`, 39 in `L2.Integration.Tests`, 73 in `L2.Network.Tests`, 131 in `L2.Commons.Tests`) and skips the 18 that need it. Those 18
were not run after this part: the MariaDB process on this machine did not accept connections.

M3d's second part delivers the character list. After the play check is accepted the client is sent its characters (`CharSelectionInfo`).
It can select one: `CharacterSelect` sends `SSQInfo` and `CharSelected`, and the client waits in Entering for the enter-world packet, which is
not ported yet. It can delete one (`CharacterDelete`), with the delay of `DeleteCharAfterDays`. `NewCharacter` offers the nine starting
classes. The tables it needs are read from `data/`: the experience table and the player templates. The race of each class is not in the
datapack, so the class table is ported from the reference's enum. The characters are read and removed through `ICharacterStore`. Its MySQL
implementation is written, but it has not run, because the database is down on this machine. The solution's tests grow by 53: 34 unit tests
in `L2.GameServer.Tests`, one in `L2.Network.Tests`, 15 over loopback sockets and the trimmed datapack in `L2.Integration.Tests`, and 3 database
tests. Without the database the solution passes 418 tests (119 in `L2.GameServer.Tests`, 40 in `L2.LoginServer.Tests`, 54 in
`L2.Integration.Tests`, 74 in `L2.Network.Tests`, 131 in `L2.Commons.Tests`) and skips the 21 that need it. Those 21 were not run.

M3d's third part delivers character creation. `CharacterCreate` (`0x0C`) runs the name checks, the appearance checks, the account's limit,
the name, the class and the race, in the reference's order, and writes the row. The row's maximum HP, MP and CP come from the level-one gains
of the class and the CON or MEN bonus, which needed two minimal loaders: the level-up table of each template and `statBonus.xml`. The start
point is `Custom/Sandbox.ini`. The insert uses the reference's columns and is checked against `sql/game/characters.sql` without a database,
but it has not run against one. The new character has no items, skills or shortcuts yet (see
[game-network-protocol.md](game-network-protocol.md#not-in-this-part)). The solution passes 484 tests without the database (164 in
`L2.GameServer.Tests`, 40 in `L2.LoginServer.Tests`, 75 in `L2.Integration.Tests`, 74 in `L2.Network.Tests`, 131 in `L2.Commons.Tests`) and
skips the 22 that need it. Those 22 were not run.

M3d's fourth part delivers the enter-world sequence. `EnterWorld` (`0x11`) loads the selected character with its items, places it at the point it
left the world at, and sends `UserInfo` and `ItemList`. The items are the minimal item layer: the templates of the items in use, the body parts with
their paperdoll slots, and the starting equipment of each class, which creation writes with the character. A character that leaves the world writes
its position, HP, MP and CP. The death and the village restart are in too: `Die` is sent when a character dies, `RequestRestartPoint` moves it to the
sandbox point and revives it with the configured shares, and a character that enters with no HP enters dead. A walk request starts the walk, and a place the client reports is taken, corrected or refused as the M3c check
decides. The sandbox start point lies in no peace zone of the shipped datapack, which a test checks. The UserInfo values that depend on the
stats come from the calculators since M5, with the defence of the body alone until the worn armour of M9a. The real-client check is not run, and the SQL of the item rows, the saved state and the item list has not run against a
database. The solution passes 549 tests without the database (208 in `L2.GameServer.Tests`, 40 in `L2.LoginServer.Tests`, 96 in
`L2.Integration.Tests`, 74 in `L2.Network.Tests`, 131 in `L2.Commons.Tests`) and skips the 22 that need it. Those 22 were not run. Running the
host also found a defect of the port's own: the client listener's packet executor was disposed twice, because the host registers the listener as a
singleton and as a hosted service, and the second disposal stopped the shutdown with an unhandled exception. It is fixed.

M3d's fifth part delivers the return to the selection and the kick from the login half. `RequestRestart` (`0x57`) writes the character as it
leaves the world, removes it from the world, and sends `RestartResponse` and the character list again, as the reference does; the account
stays in game. A kick from the login half releases the account, disconnects its client, which saves the character, and sends the logout. The
reference's refusals of a restart (enchanting, class change, trade, combat, festival) wait for those states. The solution passes 556 tests
without the database (208 in `L2.GameServer.Tests`, 40 in `L2.LoginServer.Tests`, 103 in `L2.Integration.Tests`, 74 in `L2.Network.Tests`, 131 in
`L2.Commons.Tests`) and skips the 22 that need it. Those 22 were not run.

M4 delivers the datapack's reader and its registries. `L2.GameServer.Documents` holds the shared dialect (tables, levels, funcs, effects and the
condition trees), the skill document (levels, enchant routes, effect scopes) and the item document (enchant funcs, stat funcs, item skills, capsules
and conditions). `L2.GameServer.Data` holds `DatapackRegistries`, which reads the skills, the NPC templates, the hennas, the pets, the armour sets,
the categories, the skill trees and the enchant groups on first use, and the name tables of the effects and the conditions, with 165 and 91 stubs.
The item layer's `ItemTemplates` reads the custom item files too, and the three custom switches of `General.ini` now reach the loaders. The counts
are asserted: 19,200 items, 8,144 skills (8,136 in the base files), 65,965 skill levels, 5,310 NPC templates, 180 hennas, 49 pets, 204 armour sets,
170 categories and 228 skill trees. The plan's figure of 20,892 items is not reproduced, and PLAN.md says so. The trainer's roster resolves, and
every effect and condition name the data uses is in a registry. The solution passes 612 tests without the database (244 in `L2.GameServer.Tests`,
40 in `L2.LoginServer.Tests`, 111 in `L2.Integration.Tests`, 74 in `L2.Network.Tests`, 143 in `L2.Commons.Tests`) and skips the 22 that need it.
Those 22 were not run.

M5 delivers the statistics and the combat. `Stat` has the 127 members of the reference, with their datapack names (`StatNames`). `CreatureStats` holds one
calculator per statistic, and a calculator is an immutable ordered list of functions, copied when it changes, so the set of a monster without skills is shared.
The base curves of the characteristics, the vitals, the attack, the defence and the speeds come from the templates (`NpcBaseStats`, `PlayerBaseStats`), and the
template and the level-up table of a character are read with the attack, the defence and the regeneration they need. `Formulas` has the regeneration, the
damage, the critical, the hit, the shield, the speeds, the effects and the traits, as pure functions; `AttackFlow` decides an attack when it starts and lands the
hit at its tick. The world holds the combat tables, and `CombatSettings` reads the keys of `Player.ini`, `NPC.ini`, `General.ini` and `Custom/ClassBalance.ini`.
The solution passes 720 tests without the database (348 in `L2.GameServer.Tests`, 40 in `L2.LoginServer.Tests`, 115 in `L2.Integration.Tests`, 74 in
`L2.Network.Tests`, 143 in `L2.Commons.Tests`) and skips the 22 that need it. Those 22 were not run.

M6a delivers the skill and the effect engine, with the parts of M6 that need no handler. `Skill` reads a datapack level with the reference's names and defaults, and the power as the reference's float; the four enumerations of the datapack names are checked one to one with their members. `EffectCatalogue` holds the constants of the 165 effect handlers, read from the reference's classes. `EffectList` keeps the buffs, the triggered buffs, the dances, the toggles, the debuffs and the passives, and applies the stacking by abnormal type with the reference's levels, herbs and limits. The timers end a buff on its tick and run the effect ticks at `ticks * EffectTickRatio`. The effect task runs one list per creature that holds a timed buff. At the end of M6a the solution passed 834 tests without the database (459 in `L2.GameServer.Tests`, 40 in `L2.LoginServer.Tests`, 118 in `L2.Integration.Tests`, 74 in `L2.Network.Tests`, 143 in `L2.Commons.Tests`) and skipped the 22 that need it. Those 22 were not run.

M6b delivers the party, as [party.md](party.md) describes it. `Party` holds up to nine members with a leader, the level of the party, the dispersal rules of the reference and a notice for each change. The loot rules are chosen by `ChooseLooter`, a loot change is approved by the members within 15 seconds, and the adena and the experience of a kill are split by `PartyRewards`, which takes the bonus of the party, the cutoff and the squared levels from the reference. `PartyScope` gives the `PARTY` affect scope. The solution passes 881 tests without the database (505 in `L2.GameServer.Tests`, 40 in `L2.LoginServer.Tests`, 119 in `L2.Integration.Tests`, 74 in `L2.Network.Tests`, 143 in `L2.Commons.Tests`) and skips the same 22. Those 22 were not run.

M6c delivers the target handlers, as [skills-effects-conditions.md](skills-effects-conditions.md) describes them. `Skill.GetTargetList` finds the handler of the skill's target type in a table of 34, one for each target type the reference implements, and each handler selects the objects in the reference's order. The checks the handlers share are the reference's `checkForAreaOffensiveSkills` and `checkPvpSkill`, written with the state the port has: no zone, no PvP flag and no alliance yet, so the gaps are listed in the page. The solution passes 936 tests without the database (560 in `L2.GameServer.Tests`, 40 in `L2.LoginServer.Tests`, 119 in `L2.Integration.Tests`, 74 in `L2.Network.Tests`, 143 in `L2.Commons.Tests`) and skips the same 22. Those 22 were not run.

M6d's first wave delivers the casting, the conditions the trainers' skills use, and 19 effect handlers. The second wave, committed as `5345259`, adds 27 handlers and the attack-trait methods of `CreatureStats`, and the third wave, in code and not committed, adds 7 handlers and the notices of the attack path; both are described in [skills-effects-conditions.md](skills-effects-conditions.md). The text below describes the first wave. `SkillCastFlow` starts a cast with the
reference's checks in its order (the state, the reuse, the MP and the HP, the conditions, the target and the range), and lands it on its tick
through `SkillCastTaskManager`, which the game-world bootstrap starts with the other tasks. `SkillConditions` evaluates the four checks the
trainers' skills need (the resurrection and the summon of a character, the race of a target, and the weapon of a monster), and throws on any other
check. `EffectHandlers` holds the 19 handlers, which the datapack factory now uses; every other name is a stub that throws when it is created, and
the registries lost their `Implemented` flag, which nothing read. The helpers that were missing are small: the trait defence of a creature, the
recoverable HP, the MP cost of a skill, the monster race, `StatSet.GetDouble`, and `Player.RequestRevive`. The solution passes 999 tests without
the database (622 in `L2.GameServer.Tests`, 40 in `L2.LoginServer.Tests`, 120 in `L2.Integration.Tests`, 74 in `L2.Network.Tests`, 143 in
`L2.Commons.Tests`) and skips the 22 that need it. The trainers' Power Strike, Mortal Blow and Shield Stun wait for M9a, and the trainers' Aggression
and Peace for M7; the real-client check and the bridge run are not run.

M7 delivers the zones and the monsters' intelligence. The zones are the ten types of the datapack with their shapes, the loader of the 21 zone files
(1,727 zones, which the tests count against the files), the flags on the creatures, the peace rule of the attack flow, the damage and effect zones on
the game tick, and the boss lair's admission (see [zones.md](zones.md)). The monsters are `Monster`, `RaidBoss`, `GrandBoss` and `Guard`, each an
`Attackable` with a hate list; their intelligence (`AttackableAi`, on the `AbstractAi` and `CreatureAi` levels) is run once a second by
`AttackableTaskManager`, and it does the aggro, the choice of the target, the chase and the blows, the clan's help, the two-minute fight, the return to
the spawn, one offensive skill, the drop roll and the corpse's decay. The sandbox spawns a monster on demand (`SandboxSpawner`), and four effects of
the M6d waves are written: `GetAgro`, `TargetMe`, `DeleteHate` and `ConsumeBody`. The monsters start with their full HP, which they did not before.
The solution passes 1,578 tests and skips the 27 that need MariaDB 10.4 (1,605 in all); the database half was not rerun in this slice. The real-client
check is not run. Several reference files behind the zones and the stat functions carry the GPL header; the rewrite that keeps MIT is decided and started,
with two stat functions done and the rest listed in [licensing-rewrite.md](licensing-rewrite.md) (see PLAN.md, *Licensing*).

M11 is in progress. The parts that need neither the Java oracle nor a decision are in code: the bridge's behaviours that the trainer relies on are listed
against the port in [bridge-porting-notes.md](bridge-porting-notes.md); a skill asked for during a cast is queued and started when the cast lands, as the
reference does; the `using kind` condition of a character reads its weapon and armour; and `RegenerationTaskManager` applies the reference's HP, MP and CP
regeneration to every creature of the world every three seconds, which is the largest difference a long training episode could see. The parity test,
the exact and the statistical half, was run afterwards against the Java oracle and passes (the M11 entry in PLAN.md and the table above); the per-character
on-event flag is not written, because the death penalty is out of scope by decision. The solution passes 1,251 tests with
MariaDB 10.4 running (817 in `L2.GameServer.Tests`, 171 in `L2.Integration.Tests`, 143 in `L2.Commons.Tests`, 74 in `L2.Network.Tests`, 40 in
`L2.LoginServer.Tests`, 6 in `L2.GameServer.Rl.Tests`). The trainer's `smoke_test` runs unchanged after the change and kills four monsters, with the
same `world_objects`, `agents` and `tracked_npcs` counters as before.

## What M3d found in the reference

- The reference's `Player.create` returns null when its insert fails, and `CharacterCreate` reads the result without a check, so the client
  gets no answer. The port answers `CreationFailed`.
- The reference splits an empty `ForbiddenNames` into one empty word, which every name contains, so an empty list refuses every name. The
  port drops empty words. This was read from the code and not run.
- The reference sends the client no list after `CharCreateOk`; the new character is only in its stored selection. The port does the same,
  and the real-client check will show whether the client needs the list.

- The reference answers `ProtocolVersion` with a `KeyPacket`, which carries the opcode `VersionCheck` (`0x2E`). The plan calls the reply
  `VersionCheck`; the port's class is `KeyPacket` and its opcode constant is named after the reference.
- A `ProtocolVersion` of `-2` is a ping from a newer client build. The reference disconnects that connection without a reply.
- The reference's `AuthLogin` with the link down queues nothing, so the client waits for an answer that cannot come. The port disconnects.
- The reference's character loader catches its exceptions and sends whatever it read, which can be an empty list. The port disconnects.
- The reference's paperdoll order for the character list names the right hand twice. The port keeps the order as it is.
- The reference's `CharacterDelete` refuses a clan member and a clan leader. The port has no clans, so it makes no such check.
- The reference's `RequestRestart` (`0x57`) returns the character to the selection. The village restart after a death is `RequestRestartPoint`
  (`0x7D`), which the port answers.
- The reference's `doRevive` raises a vital only when it is below its share, so a revive never lowers a vital. The port does the same.

## What M3 found in the reference

- The reference's region switch sends delete-object packets to the old neighbourhood without an instance check. The port's switch will
  filter by instance when the packets arrive in M3d.
- The reference's `WorldRegion.setActive` turns a region's AI off by teleporting drifted mobs to their spawn; the port stops them and leaves
  the spawn return to M7.
- The reference's `ValidatePosition` decision compares the distance with the move speed in units per second, not per tick. The port keeps
  that comparison.
- An arrived move keeps its `_move` in the reference, so `isMoving` stays true after arrival. The port clears it at arrival.
- The reference's `Instance` has a facade with an allowance list that nothing in the engine calls. The port has no facade.

## What M2 found in the reference

- The reference's `Server.ini` for the login half has `LoginTryBeforeBan = 999`, `LoginBlockAfterBan = 90000` and flood
  protection off. The code defaults are 5, 900 and on. The port reads the file's values.
- The login code and the game code disagree on the `ServerStatus` age attribute: the game half sends `0x05`, which the login
  half reads as its test-server flag. The port uses `0x06` on both sides.
- The reference's `LoginFail` does not close the connection, but its banned-address path sends `LoginFail` before `Init`, which
  uses up the static phase of the cipher. The port disconnects a banned address before `Init`.
- The reference keeps ten RSA-512 pairs in the game server table that nothing uses. The port does not create them.
- The reference's documentation says an unknown server id also needs the alternate-id flag. The code does not check it for an
  unknown id. The port follows the code.

## What M1 found in the reference

- `ref:docs/02-networking-engine.md` says a frame with a declared length of two or less disconnects the client. The code
  skips it as a keep-alive. The port follows the code.
- `ref:docs/03-cryptography.md` says every caller pads to a whole block with a full block when aligned. That is true for the
  login client. The server link pads only when the length is not already a multiple of eight.
- `Client.write` swallows every exception, and `WritablePacket.writeHeader` casts the frame length to `short`. The port logs
  both and refuses to send an oversized frame.
- `LoginClient.close(LoginFailReason)` sends `LoginFail` and does not close the connection. The login protocol must not copy
  that ordering (see [networking.md](networking.md)).
- The reference's packet pool does not preserve the order of one client's packets. The port does.

M0 delivers: the solution with its analyzer posture; the INI reader with sections; the duration grammar;
the scheduler on worker threads; the object-id allocator; the start-up database cleanup copied from the
reference; the merged configuration tree; the schema copy and installer with its three modes; the Kamael
preflight and operator script; the host with ordered start-up and role selection; and tests (119 in all; 12 of them need a database, and all 119 pass on a live MariaDB).

## What M0 found in the reference

- The reference database `l2jmobiush5` lacks 7 of the 10 indexes declared by its own SQL. The installer
  reports them and does not create them in `existing` mode. See [database.md](database.md).
- The plan said the MIT header is on every `ref:java/**/*.java` file. It is on 1014 of 1994. [NOTICE](../NOTICE)
  carries the notice for the whole port.
- The plan listed 26 `.ini` files and 46 `Custom/` files for the game tree. There are 23 and 45.
- The reference's `Database.ini` and its documentation disagree on whether login and game use one schema.
  The shipped configuration uses one. The port follows the configuration.

## Size estimates

Working days, one developer. These are first estimates made before each milestone, with the wide bands the
plan asks for on M4a and M6d. The **actual** column is filled in at each milestone boundary.

| Milestone | Estimate | Actual |
|---|---|---|
| M0 Foundation | 4 to 6 | in progress |
| M1 Crypto and network | 4 to 6 | |
| M2 Login server and link | 8 to 12 | |
| M3a Bootstrap and world | 5 to 8 | |
| M3b Dynamic instances | 4 to 6 | |
| M3c Game time and movement | 6 to 9 | |
| M3d Enter world | 8 to 12 | |
| M4a XML dialect | 15 to 25 | |
| M4b Registries | 6 to 10 | |
| M5 Stats and combat | 10 to 15 | |
| M6a Skills core | 10 to 15 | |
| M6b Party | 3 to 5 | |
| M6c Target handlers | 5 to 8 | |
| M6d Effect handlers | 20 to 35 | The first three waves (53 of 165) are in code. |
| M7 Mobs, guards and sandbox | 10 to 15 | |
| M8 Bridge contract minimum | 5 to 8 | |
| M9a Items contract minimum | 6 to 10 | |
| M9b Enchant, henna, warehouse | 8 to 12 | In progress: the enchant functions, the enchant process, the client's path to it, the hennas, the item handlers including the calculator and the dice, the private warehouse with its freight and refund containers, the freight's package deposit, the elemental attributes and their release, and the armour sets (the ordinary, shield and +6 skills and the attribute bonuses) are in code and tested; the clan warehouse, the refund's merchant, the enchant options and skills and the remaining handlers wait. |
| M10a Servitors | 4 to 6 | in code and committed; the trainer's smoke test runs unchanged and kills monsters |
| M10b Pets | 6 to 8 | |
| M11 Full bridge and parity | 10 to 15 | Done in code. The bridge porting notes are written, the cast queue and the character's `using kind` conditions are fixed, and the regeneration task is in code; `arena_loop` and a one-iteration `train_ppo` run unchanged. The Java-oracle parity harness is `tools/parity/`: the exact half passes 68 checks and the statistical half over 100 fights passes. Four defects were found and fixed (class passives, NPC template passives, conditional stat functions, the bridge's item order). The status update reached the target's listeners with M3e; the death penalty is out of scope by decision. |
| M12a Admin registries | 6 to 8 | In code and committed (`af7a22a`). |
| M12b Admin rest | 6 to 10 | In code. The character and world tools, the rewritten menus and the voiced class master; the commands that need an unported system wait. |
| M13 Hardening and release | 8 to 12 | In code. The hardening code, its page, the appendices and `README.md` are written; the real-client check and the opcode list stay open. |
| O1 PvP, PK, duel | 15 to 25 | |
| O2 Olympiad | 20 to 30 | |

## Documents

- [solution-layout.md](solution-layout.md): projects, packages, analyzer rules and their suppressions.
- [configuration.md](configuration.md): the merged `config/` tree and how it differs from the reference.
- [database.md](database.md): preparing the C# schema copy, the installer modes, and the Kamael check.
- [ci.md](ci.md): the workflow and what it runs.
