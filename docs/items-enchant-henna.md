# Items, equipment and shots

This page covers the item layer of M9. Its first part, M9a, is the contract minimum: the item templates, the inventory and the paperdoll, the penalties of
weight and grade, the armour sets, the shots and the arrows, and the bridge's items. The second part, M9b, is the client-demo features: the warehouse, the
enchanting, the elemental attributes, the hennas and the remaining item handlers. M9b is in progress: the enchant functions, the enchant process, the
client's path to it, the hennas, the conditions of an item, the item skills, the extractable items, the calculator and the dice, the private warehouse
with its freight, refund and package paths, and the elemental attributes with their release are in code.

## The item templates

The templates are read from `data/stats/items` by the datapack's item reader (`ItemTemplates`, over `ItemDocument`). An item keeps its id, name, class
(weapon, armour or other), body part and the attributes the item layer reads: the weight, the crystal grade, whether it stacks, whether it may receive an
elemental attribute, the weapon, armour and other class, the handler, the shots of the weapon, and the stat functions.

- **Weapon class.** The datapack's 16 classes and the port's `None` (17 values), as the reference's `WeaponType`.
- **Armour class.** Light, heavy, magic, sigil and shield, with `None` (six values), as the reference's `ArmorType`.
- **Other class.** The reference's `EtcItemType` has 33 values. The port keeps all of them, and every `etcitem_type` of the datapack has one. The plan's
  count of 39 does not match the reference's enumeration; the reference has 33.
- **Crystal grade.** D, C, B, A and S, with `S80` and `S84` counted as S. The grade's level is the one the expertise penalty compares.
- **Handlers.** The item's `handler` names what it does when used. Six are shot handlers: `SoulShots`, `SpiritShot`, `BlessedSpiritShot`,
  `BeastSoulShot`, `BeastSpiritShot` and `FishShots`. The fishing shot is refused, since the port has no fishing.

## The inventory and the paperdoll

A character's items are a `PlayerInventory` (an `ItemContainer`). The container adds a count, stacks a stackable item onto the stack of its id in the
inventory, destroys a count, and gives the weight of what it holds. A new item takes a new object id from the source the container is given, and the
first place after the others in the inventory.

The paperdoll takes the body parts of the items through the 25 slots of `Paperdoll`. The rules of the reference decide what a new item displaces:

- a two-handed weapon takes the right hand and takes the shield off the left;
- a shield takes a two-handed weapon off the right hand;
- a full armour takes the chest and the legs, and legs take the full armour off;
- a ring or an earring takes the free one of its pair, and the first one when both are worn.

An item that cannot be worn (an etc item, or a body part the paperdoll does not take) is not equipped.

From a client, `UseItem` (`0x19`) on a wearable item puts it on or takes it off, and the character is sent its item list and its info again. The
reference's other refusals of a use (trading, a private store, fishing, a cast) do not exist in the port; a use while dead is refused with a line.

A worn item's stat functions are applied to the character, with the item as their owner, and removed when the item comes off. The functions are the item's
`<stat>` elements, and the enchant functions of M9b, which the item document adds to every weapon and armour and which the item loader gives every graded
piece of armour for its HP. A function with a condition is still not applied.

## The penalties

The weight and the grades are penalties of the datapack's skills, as the reference gives them. Each one is applied to the character as a passive skill,
and the level of the skill is the penalty's level.

- **Weight.** The weight limit is the constitution bonus times 69,000, times the `weightLimit` stat. Below half of it there is no penalty. From half the
  penalty is level 1, from two-thirds level 2, from four-fifths level 3, and at the limit or over it is level 4. The skill is 4270.
- **Weapon grade.** The weapon's grade, less the expertise (the level of skill 239), gives the level, between 0 and 4. The skill is 6209.
- **Armour grade.** The same, with the highest grade of what is worn other than the weapon. The skill is 6213.

The passive skills are not listed in the observation's effects, as the reference does not list its passives. They are kept with the character's passives.

## Armour sets

A set is complete when each body part it names has one of its pieces worn. The body parts are the chest, the legs, the head, the gloves and the feet; the
shield is not one of them, because the reference's `containAll` does not read it. A complete set gives its skills (`skill`); while its shield is worn it also
gives its shield skills (`shield_skill`), which the reference applies from `containShield`; and while every part it names is at +6 or more it gives its
`enchant6skill` skills, as its `isEnchanted6` checks. All three kinds are passive, applied through the effect list, and they go with the set when it stops
being complete or with the shield when it comes off. An enchant level that changes while the item is worn refreshes the set, so a part that reaches +6
gives the enchant skill at once.

A complete set also adds the attribute bonuses of its `str`, `dex`, `con`, `int`, `wit` and `men` elements to the character's base attributes. The port
follows the reference's `FuncArmorSet` (`Stats.ArmorSetFunc`): only a character gets the bonus, and it reads the set of the chest it wears when the attribute
is calculated. The earlier port read the shield as a part of completeness and required it for the set's ordinary skills; the reference does not, and the
bridge test now records its behaviour.

## Shots and arrows

A shot is used from the inventory. It needs a weapon of its grade in the right hand, and the kind it charges must not be charged already. The shot takes
the number of shots the weapon's datapack gives (`soulshots` for the soul shots, `spiritshots` for the spirit and the blessed shots, one at least), and
the kind is charged for the character's next attack. The attack then doubles its damage, as the M5 formulas read the charge.

- The soul shots are `SoulShots` and `BeastSoulShot`; the spirit shots are `SpiritShot` and `BeastSpiritShot`; the blessed spirit shot is
  `BlessedSpiritShot`.
- An automatic shot is used before each attack of the character, while it has one. The first one is charged when the character is loaded, as the
  reference's recharge does.
- A bow takes one arrow for each shot, a crossbow one bolt. Without one, the attack is refused, as the reference's attack is.
- From a client, `UseItem` on a shot reaches the `Shots` item handler, which charges it through the same rule; this closes the client's half of the M9a
  shot criterion, which had only the bridge's automatic shots.

## The warehouse, the freight and the refund

A character keeps items in three containers other than its inventory: the private warehouse, the freight and the refund. Each is a `Warehouse`
(`Items/Warehouse.cs`), an `ItemContainer` whose base location is its own, so the items it creates carry `WAREHOUSE`, `FREIGHT` or `REFUND` in the item
table and the client's item layout.

- **The private warehouse** has the shipped places of the race (120 for a dwarf, 100 otherwise) plus the `whLimit` statistic, as the reference's
  `getWareHouseLimit` reads them. The two shipped values are the ones the port hardcodes, the way it hardcodes the inventory limits.
- **The freight** has the `MaximumFreightSlots` places of `Player.ini` (200) plus the `freightLimit` statistic.
- **The refund** keeps the newest twelve items and drops the oldest beyond them, as the reference's `PlayerRefund` does. The port has no merchant yet, so
  nothing fills it; it is here for the trading milestone.

A transfer moves a whole item with its object id and its enchant level, joins a stackable item to the stack of its id in the target, or splits a count off a
stack with a new object id from the target's source. A worn item, an item the target no longer holds, or a transfer to no container moves nothing.

The client's path is the reference's two packets, and the window is opened by the administrative command `//warehouse`:

1. **`//warehouse deposit`** sets the private warehouse as the character's active container and sends `WareHouseDepositList` (`0x41`) with the carried items
   the template allows to be deposited and the Adena the character has.
2. **`SendWareHouseDepositList`** (`0x3B`) names an object id and a count for each item. The list is checked whole before anything moves: every item must be
   carried and the warehouse must hold a place for each new stack. An item that is worn, a quest item, an item `is_depositable` refuses, or one of the
   active enchant items is skipped, as the reference skips it. The changes go to the client as `InventoryUpdate`.
3. **`//warehouse withdraw`** sends `WareHouseWithdrawalList` (`0x42`) with the warehouse's items.
4. **`SendWareHouseWithDrawList`** (`0x3C`) moves the counts back. The character must be able to take the places and the weight; the changes go to the
   client as `InventoryUpdate`.
5. **`//warehouse package`** sends `PackageToList` (`0xC8`) with the account's other characters. The list is read from the store, as the reference reads
   it once when the character enters the world.
6. **`RequestPackageSendableItemList`** (`0xA7`) names the recipient and is answered with `PackageSendableList` (`0xD2`): the recipient's object id, the
   character's Adena, and the carried items whose template is `is_freightable`. The reference's availability rules apply, so a worn item, a quest item and
   one of the items of an enchant in progress are left out.
7. **`RequestPackageSend`** (`0xA8`) names the recipient and the items with their counts. The list is checked whole before anything moves: every item must
   be carried in the count asked for and freightable, the recipient must be another character of the account, the recipient's freight must have a place for
   each new stack, and the character pays `FreightPrice` Adena (1000 in the shipped `Player.ini`) for each item named. The items go to an online
   recipient's own freight container, and to the store rows of an offline one; the changes and the character's info go to the client.

The sandbox has no warehouse keeper and no freight keeper NPC, so the administrative command opens the windows; once open, the client's own packets work as
the reference's do. Three parts are not ported and are recorded here as differences:

- **The clan warehouse** needs clans, which the port does not have yet; its kind four of the window packet waits for them.
- **The freight's own rules** differ in two places. The reference refuses a package from a character that is not near a freight keeper and from a character
  with karma unless its configuration allows it; the sandbox has no such NPC and no karma rule for the freight, so neither check is made. The reference
  also reads the account's character list once at enter world, while the port reads it when a window opens.
- **The refund** has no client path until a merchant fills it.

The warehouse and the freight are persisted in the `items` table under their own `loc` values, the way the carried items are: loaded when the character
enters the world and written back with it when it leaves (`ICharacterStore.ListContainerItems` and `SaveContainerItems`). The reference writes each
change at once; the port writes them with the rest of the character, as it does the hennas. A package to an offline character is the exception: its rows
are written at once, because the recipient is not there to write them. The refund is not stored: it lives as long as the character does.

The tests are `WarehouseTests` for the containers and their rules, the two cases of `CharacterLoaderSaveTests` for the load and the save, the case of
`MySqlCharacterStoreTests` for the SQL, and the loopback `WarehouseClientTests` and `FreightClientTests`.

## The conditions of an item and the item's skills

A carried item's conditions are checked before it is used or worn, as the reference's `UseItem` checks them (`ItemConditions`, over the same
evaluator as a skill's condition). The item is both the effector and the target of the check, as the reference passes the player twice. A check
the port cannot evaluate refuses the use and is logged once; a failed check sends the port's "You cannot use this item now" line, because the
port has no system-message packet. A worn item is not checked again, as the reference does not check it either. The checks the evaluator
supports are in [skills-effects-conditions.md](skills-effects-conditions.md#conditions).

An item whose `handler` is `ItemSkills`, `ItemSkillsTemplate` or `Elixir` gives the skills of its `<skills>` block (`Player.UseItemSkills`):

- each skill is built from the datapack and applied at once, with no cast time, through the trigger path of the cast flow, so its reuse starts
  and its effects land as a normal cast's would;
- an item skill with a stub effect, a condition the port cannot test, a reuse that has not passed, or an item the skill spends that the
  character lacks refuses the use before anything changes;
- the item is spent by its default action (`CAPSULE` and `SKILL_REDUCE` with `immediate_effect`, and no skill of its own spending an item),
  and the client is sent the change and its new information.

The reuse delay of an item (`reuse_delay`) is tracked as the reference tracks it (`Player.ItemReuseStamps`, the item time stamps of the reference's
`Creature`). A used item whose handler reports success starts its delay; a second use inside the delay is refused with the time that is left, and the
items of one `shared_reuse_group` are disabled together. The stamps are kept in game ticks while the character plays and written to
`character_item_reuse_save` as wall-clock times when it leaves the world, so a delay that was still running goes on when the character comes back; a stamp
with ten milliseconds or less left is dropped at the restore, as the reference drops it. The client is told the time of a shared group with
`ExUseSharedGroupItem` (`0xFE 0x4A`) after a use, on a refusal, and at enter world for the delays the character left with. The reference also reads the
delay when a pet uses an item and when the automatic use runs; the port has neither, and it does not read `equip_reuse_delay`, which disables the active
skills of a worn item, since the port applies the skills of a worn item as functions and effects rather than as active skills.

An item whose `handler` is `ExtractableItems` gives the products of its `<capsuled_items>` (`Items.Handlers.ExtractableItems`): the pack is
spent first, each product's chance is rolled, its count is multiplied by `RateExtractable`, and the products are added. A stackable product is
one stack; a non-stackable one gives one item for each count. The use is refused when the inventory is over 80 per cent of its places, as the
reference refuses it. Two differences are recorded here: the chance is read as a percentage, as the data writes it (the reference's handler
rolls it over 100000, which looks like a defect of the reference, and its own `RestorationRandom` reads its chances as percentages); and the
reference's loop that repeats until the minimum number of products is extracted is cut off after a pass that adds nothing, because the
reference's loop would never end when no chance passes.

The two effects that give items to a capsule's or an extractable item's skill are handlers now (`Effects.Restoration` and
`Effects.RestorationRandom`). `Restoration` gives one item of its fixed count without the extractable rate, as the reference does;
`RestorationRandom` rolls its groups as a chance out of 100 and gives the items of the group the roll falls in, each count multiplied by
`RateExtractable` and enchanted in its range. Both send the item list; the reference's per-item "you obtained" lines are not sent, since the
port has no system-message packet.

## The calculator and the dice

Two etc items only show something to the client:

- **The calculator** (`handler` `Calculator`, the reference's item 4393) answers with `ShowCalculator` (`0xE2`) carrying the item's id, which
  opens the client's calculator. The item is not spent.
- **The dice** (`handler` `RollingDice`, the reference's items 4232 and 4625 to 4628) rolls a number from one to six and shows `Dice` (`0xDA`)
  with the roller, the dice item, the number and the point the die lands at. The roller and the characters that see it receive the packet, and the
  line "NAME has rolled a N." goes to the roller and to the witnesses.

The die lands forty units in the direction the character faces, as the reference computes it. The reference then moves the point onto the geodata;
the port ships no geodata, so the computed point is used. The throw is guarded by the `RollDice` row of `FloodProtector.ini` (42 ticks in the shipped
file), read through the client; a refused throw answers "You may not throw the dice at this time. Try again later.". The number is announced to
everyone who sees the roller when it stands in a peace zone, otherwise to its party. The reference refuses a throw in the Olympiad, which the port
does not have (O2), and its system message is the port's line of text.

The two handlers are `Items.Handlers.Calculator` and `Items.Handlers.RollingDice`, registered in the item table. The tests are
`CalculatorHandlerTests`, `RollingDiceHandlerTests` and the two new cases of the loopback `UseItemClientTests`.

The item reuse delay is tested by `ItemReuseTests` (the delay, the shared group, the clock and the wall-clock stamps), the new cases of
`CharacterLoaderSaveTests` and `MySqlCharacterStoreTests` (the load, the save and the SQL), and the two new cases of `UseItemClientTests` (the refusal
and the delay told at enter world).

## Enchanting

The enchant data is read by `GameData` with the other tables:

- `EnchantItemData.xml` gives the 62 scrolls and the 20 support items the trimmed file keeps, by item id. A scroll knows the grade it enchants, the
  highest level it reaches, the bonus it adds and its kind: a weapon or an armour scroll, a blessed one, and a safe one (the ancient crystal scrolls).
  An entry whose item the datapack lacks, or whose item is not a scroll of that kind, is skipped, as the reference logs it and goes on.
- `EnchantItemGroups.xml` gives the four item groups (`ARMOR_GROUP`, `FULL_ARMOR_GROUP`, `FIGHTER_WEAPON_GROUP`, `MAGE_WEAPON_GROUP`) with the chance of
  each enchant range, and the one scroll group (0) whose rates pick the item group of an item from its body part and its magic-weapon flag.
- `stats/enchantHPBonus.xml` gives the HP an enchanted piece of armour adds, one row per grade and one entry per level, with the full armour's 1.5
  modifier.

The enchant functions are `Stats.EnchantFunc` and `EnchantHpFunc`, built by `EnchantFuncs` with the item as their owner, so they come off with the item and
read its current level when the statistic is calculated. They follow the reference's `FuncEnchant` and `FuncEnchantHp`:

- the power and magic defence add the level, and three more for each level above three;
- the magic attack adds 4 with S, 3 with A, B or C and 2 with D or none, doubled above three;
- the physical attack adds a rate by grade, by the weapon class (bow, crossbow, the other two-handed weapons) and by the hand;
- the enchant HP adds the grade's row for the level, times 1.5 for a full armour.

The function runs at order 0, as the reference's `ENCHANT` does, so the multipliers of the later orders apply to it too; the enchant HP runs at 40, after
the additions, so its value is added as it is. The +4 skill of an item (`enchant4_skill`) is given when the item is worn at level 4 or more and taken away
when it comes off or falls below 4.

The process is `Items.EnchantEngine.TryEnchant`, which the reference keeps inside its `RequestEnchantItem` packet:

1. **The checks.** The item is in the inventory or on the paperdoll and is not on `EnchantBlackList`; a scroll that names items takes this one, and no
   other scroll's list names it; the scroll's grade, kind and maximum level match it; and with `DisableOverEnchanting` an item at the scroll's maximum is
   refused.
2. **The chance.** The item group's range for the item's current level, plus the scroll's bonus and the support item's bonus, capped at 100. A group the
   data does not define is a refusal, as in the reference.
3. **The outcome.** Success raises the level by one when the group's own chance is above zero. A safe scroll's failure keeps the level. Any other failure
   takes the item off; a blessed scroll then sets the level to zero, and any other scroll destroys the item.

The crystals of a destroyed item are not given back: the port has no crystal economy.

### The client's path

The reference drives an enchant in four steps, and the port keeps them:

1. **`UseItem`** (`0x19`) on a scroll. The item's `handler` names `EnchantScrolls` (`Items.Handlers.EnchantScrolls`), which makes the scroll the
   character's active enchant item and sends `ChooseInventoryItem` (`0x7C`) with the scroll's item id. The use is refused while a cast runs and while
   another enchant is already in progress.
2. **`RequestExTryToPutEnchantTargetItem`** (`0xD0 0x4C`) with the target's object id. The scroll's checks are run against the item, and the answer is
   `ExPutEnchantTargetItemResult` (`0xFE 0x81`) with the item's object id, or zero when the scroll does not fit. An accepted target starts the two-second
   delay the reference's anti-automation check uses.
3. **`RequestExTryToPutEnchantSupportItem`** (`0xD0 0x4D`), optionally, with the support item's object id. The answer is
   `ExPutEnchantSupportItemResult` (`0xFE 0x82`) with its object id, or zero.
4. **`RequestEnchantItem`** (`0x5F`) with the target's object id. `Items.EnchantAttempt` runs the reference's checks in its order, spends the scroll and
   the support item, draws the outcome and reports the changes as `InventoryUpdate` (`0x21`); the result is `EnchantResult` (`0x87`) with the reference's
   codes: 0 for a success, 2 for a refusal, 3 for a blessed failure, 4 for a destroyed item and 5 for a safe failure. The character's info is sent again,
   and a successful enchant of a worn item sends the item list too, because the client keeps the old level of a worn item.

The reference's two-second delay is enforced as a refusal, because the port has no punishment manager; the reference punishes a request that comes sooner
as automation. The reference's system messages about the enchant (the target prompt, the safe and blessed failures, the refusal) are sent as the port's
HTML line, since the port has no system-message packet. The reference's `SkillList` after a +4 armour gains its skill is sent: the skill is added to the
character's known skills, and its notifier tells the client. The enchant log (`enchant.items`) is not written.

## Elemental attributes

`data/ElementalAttributeData.xml` gives the 30 items that bestow an attribute — six stones, six rough ores, six crystals, six jewels and six energies —
each with its element and its kind. `Data.ElementalAttributeData` reads the file; an entry whose item the datapack lacks is skipped, as the reference
skips it. The kind decides the highest value the item reaches (3, 3, 6, 9 and 12) and the chance of the attempt.

An item holds its attributes on its instance (`ItemInstance.SetElement`, `GetElemental`, `ClearElement`). A weapon's attack element is its template's
first attribute, or its own first, or none; an armour has no attack element and instead one resistance for each element. A template with any attribute of its
own gives the client its values instead of the item's, as the reference's getters do; no item of the trimmed datapack has a template attribute.

- **The statistics.** A worn item's attributes are added to the character: a weapon's as the element's power, an armour's as its resistance, at order `0x40`,
  as the reference's `ElementalStatBonus` adds them. They are owned by the attribute, so they come off with the item, and a change of value while the item
  is worn re-applies them. The character's attack element is the worn weapon's attribute when it has one, as the reference's `CreatureStat` reads it first.
- **What the client sees.** The item entry of `ItemList`, `InventoryUpdate` and the warehouse windows writes the item's attack element and power and its
  six resistances, where it wrote the reference's defaults before. `UserInfo` writes the character's own attack element and resistances.
- **The stone.** `UseItem` on a stone reaches the `EnchantAttribute` handler, which makes it the character's active attribute item and sends
  `ExChooseInventoryAttributeItem` (`0xFE 0x62`) with its element and the highest level of its kind. The client then sends
  `RequestExEnchantItemAttribute` (`0xD0 0x35`) with the item's object id, or -1 for a cancel; `Items.AttributeEnchant` runs the reference's checks in its
  order. A weapon gains 20 for its first attribute and 5 for each later one, an armour 6; the value stops at the highest level of the stone's kind. An armour
  receives the element opposite to the stone's, may hold three attributes, and may not hold both of a pair of opposites. A stone whose target already sits
  at the level's limit is refused without being spent. The roll uses the chance of the stone's kind from `Player.ini` (`EnchantChanceElementStone`,
  `…Crystal`, `…Jewel`, `…Energy`); a failed roll still spends the stone. The attempt answers with `InventoryUpdate`, `ExAttributeEnchantResult`
  (`0xFE 0x61`) with the power it added, and the character's info.
- **The cancel.** `RequestExCancelEnchantItem` (`0xD0 0x4E`) closes a scroll enchant the client abandoned: the error result and the active scroll cleared.
- **Persistence.** The attributes are rows of `item_elementals`, read with the items at enter world and replaced with them at the save. The port deletes the
  rows of an item that loses its attributes or is destroyed in play at the character's next save; a row left by a character whose items were destroyed
  between two saves is removed by the start-up orphan cleanup (`IdCleanupQueries`), where the reference deletes it at once.
- **The release.** `//releaseattribute` opens `ExShowBaseAttributeCancelWindow` (`0xFE 0x74`) with the items whose attributes may be taken off and the
  price of each, as the reference's `ReleaseAttribute` bypass does from a merchant. `RequestExRemoveItemAttribute` (`0xD0 0x23`) names the item and the
  element; the price of `Items.ElementalRelease` is charged (50,000 for an S weapon and 40,000 for an S armour, 100,000 and 80,000 for S80, 200,000 and
  160,000 for S84, and nothing below S), the attribute is removed with its function if the item is worn, and the client is sent `UserInfo`,
  `InventoryUpdate`, a line of text and `ExBaseAttributeCancelResult` (`0xFE 0x75`). The reference keeps the last price in a field and so charges a
  lower-grade item the previous price; the port charges nothing for those grades. The reference sends a system message that names the enchant level and
  the resistance; the port sends one line, because it has no system-message packet. The sandbox has no merchant with the reference's bypass, so the
  administrative command opens the window; the client's own request then works as the reference's does.

The tests are `ElementalItemsTests` for the table, the item's values and the statistics, `ElementalReleaseTests` for the price and the removal,
`AttributeEnchantTests` for the process, the two elemental cases of `CharacterLoaderSaveTests`, the case of `MySqlCharacterStoreTests`, and the loopback
`AttributeEnchantClientTests` and `AttributeReleaseClientTests`.

## Hennas

The hennas are the High Five symbols: up to three dyes drawn on a character, each giving some attributes and taking others. `Data.Hennas` reads the 180
entries of `data/stats/hennaList.xml` in the file's order, with the six attribute deltas, the dyes and Adena a draw costs and a removal gives back, and
the classes that may wear the henna.

- **The slots.** A base class has none, a first profession two and a second or third three, as the reference counts them from the class hierarchy
  (`PlayerClasses.LevelOf`). A draw goes into the first empty slot.
- **The attribute function.** `Stats.HennaFunc` is added to the character's six attribute statistics. It reads the worn hennas when the statistic is
  calculated, so a change needs no recalculation. Each attribute's total from hennas is capped at five, as the reference's `recalcHennaStats` caps it;
  a negative total is not capped.
- **The window.** The client's packets are `RequestHennaItemList` (`0xC3`) and `RequestHennaItemInfo` (`0xC4`) for the draw window, `RequestHennaEquip`
  (`0x6F`) to draw, and `RequestHennaRemoveList` (`0x70`), `RequestHennaItemRemoveInfo` (`0x71`) and `RequestHennaRemove` (`0x72`) for the removal.
  The answers are `HennaEquipList` (`0xEE`) for the draw list, `HennaItemDrawInfo` (`0xE4`), `HennaRemoveList` (`0xE6`) and `HennaItemRemoveInfo` (`0xE7`);
  `HennaInfo` (`0xE5`) is sent at enter world and after each change.
- **The draw.** The free slot, the class, the dyes the character carries and the Adena fee are checked; the dyes and the fee are spent; the change goes to
  the client as `InventoryUpdate`, and `HennaInfo`, the character's info and a line follow. The removal checks the fee, gives the dyes back and takes it.
- **The window's entry.** The reference opens the henna window from a symbol maker NPC, and the sandbox has no service NPC, so the administrative
  command `//henna` opens it (see [administration.md](administration.md)).
- **Persistence.** The worn hennas are read with the character and written back when it leaves (`character_hennas`, `class_index` zero because the port
  has no dual class). The reference writes each change at once; the port writes them with the rest of the character.
- **The counting difference.** The reference's `HennaEquipList` writes the whole list's count and then skips the hennas whose dye the character does not
  carry, which leaves the count wrong. The port keeps only the entries it writes and counts those.

## The bridge's items

- **Grants.** An agent created with items gets them added to its starting equipment, and the ones asked to be worn are put on, which takes the slot
  the starting equipment held. The reference replaces the starting equipment when a request names items; the port adds to it, which is recorded as a
  difference in [grpc-training-bridge.md](grpc-training-bridge.md).
- **Consumables and automatic shots.** They are kept on the agent, and each load and each reset tops the consumables up to their counts and turns the
  automatic shots on again.
- **Equip.** `EquipItem` puts on the first carried item of the id. An item that cannot be worn, or that the agent does not carry, is refused and counted
  in `actions_failed`.
- **Observation.** The items are listed with their count, their paperdoll slot (or -1 when carried) and their enchant level, and `weapon_item_id` is the
  worn weapon.

## Persistence

The character's carried and worn items are written back when it leaves the world, with its place and vitals. The store deletes the carried and worn rows of
the character and inserts the current ones, in one transaction, keeping the object ids. The in-memory store and the bridge tests exercise this; the MySQL
statements are not run against a database in this milestone's checks.

## What is not done

- The system-message packet, the enchant log and the crystals of a destroyed item (M9b). The enchant's own packets are in code; the lines that answer it
  are HTML pages, and a destroyed item gives no crystals.
- The skill enchant (`EnchantSkillGroups`) and the enchant options (`EnchantItemOptions.xml`). The skill enchant waits for the skill-enchant packets of
  the skill layer. The enchant options name entries of the augmentation option pool
  (`data/stats/augmentation/options`), which the datapack trim drops with the rest of `augmentation/`; without that pool an option names no skill and no
  statistic, so the file is not read.
- The fishing shot: the port has no fishing, so the handler is refused.
- The clan warehouse, which needs clans; and the refund, which waits for a merchant with a trade window. The private warehouse, the freight's withdrawal
  and the freight's package deposit are in code (M9b).
- The remaining item handlers, each with the reason it waits: `Book` (the `data/html/help` pages are not in the trimmed datapack), `SummonItems`
  and `PetFood` (the pets are M10b), and the handlers of the unported systems (`Bypass`, `Maps`, `Recipes`, `MercTicket`, `Seed`, `Harvester`,
  `Disguise`, `NicknameColor`, `CharmOfCourage`, `TeleportBookmark`, `SpecialXMas`, `SevenSignsRecord`, `EventItem`). An item that names one of them is
  logged once and its use does nothing.
- The extractable rate of the reference's chance roll (see above).
- `equip_reuse_delay`, which disables the active skills of a worn item in the reference; the port's worn skills are functions and effects, not active skills.
- The client check: no client has equipped an item, fired a shot or enchanted anything in the port.
- The shot count per attack is the weapon's datapack attribute, as the port reads it. The reference's handler is the source to confirm it against when a
  client run is possible.
