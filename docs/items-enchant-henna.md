# Items, equipment and shots

This page covers the item layer of M9. Its first part, M9a, is the contract minimum: the item templates, the inventory and the paperdoll, the penalties of
weight and grade, the armour sets, the shots and the arrows, and the bridge's items. The second part, M9b, is the client-demo features: the warehouse, the
enchanting, the hennas and the remaining item handlers. M9b is not started.

## The item templates

The templates are read from `data/stats/items` by the datapack's item reader (`ItemTemplates`, over `ItemDocument`). An item keeps its id, name, class
(weapon, armour or other), body part and the attributes the item layer reads: the weight, the crystal grade, whether it stacks, the weapon, armour and
other class, the handler, the shots of the weapon, and the stat functions.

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

A worn item's stat functions are applied to the character, with the item as their owner, and removed when the item comes off. The functions are the item's
`<stat>` elements. The enchant functions and the functions with a condition are not applied yet (M9b): the armour's base defence is an enchant function,
so the armour gives no defence beyond what its `<stat>` elements give until enchanting comes.

## The penalties

The weight and the grades are penalties of the datapack's skills, as the reference gives them. Each one is applied to the character as a passive skill,
and the level of the skill is the penalty's level.

- **Weight.** The weight limit is the constitution bonus times 69,000, times the `weightLimit` stat. Below half of it there is no penalty. From half the
  penalty is level 1, from two-thirds level 2, from four-fifths level 3, and at the limit or over it is level 4. The skill is 4270.
- **Weapon grade.** The weapon's grade, less the expertise (the level of skill 239), gives the level, between 0 and 4. The skill is 6209.
- **Armour grade.** The same, with the highest grade of what is worn other than the weapon. The skill is 6213.

The passive skills are not listed in the observation's effects, as the reference does not list its passives. They are kept with the character's passives.

## Armour sets

A set is complete when each part it names has one of its pieces worn. A part is the chest, the legs, the head, the gloves, the feet or the shield, and a
set with a shield part needs the shield too. A complete set gives its skills (`skill`), and while its shield is worn it also gives its shield skills
(`shield_skill`). The skills are passive, and they go with the set when it is no longer complete.

Two parts of a set are not applied yet: the attribute bonuses of its `str` and `con` elements (the attributes are the stat functions of M5, and the bonus is
read from the set), and the enchant skill of its `enchant6skill`, which waits for enchanting (M9b).

## Shots and arrows

A shot is used from the inventory. It needs a weapon of its grade in the right hand, and the kind it charges must not be charged already. The shot takes
the number of shots the weapon's datapack gives (`soulshots` for the soul shots, `spiritshots` for the spirit and the blessed shots, one at least), and
the kind is charged for the character's next attack. The attack then doubles its damage, as the M5 formulas read the charge.

- The soul shots are `SoulShots` and `BeastSoulShot`; the spirit shots are `SpiritShot` and `BeastSpiritShot`; the blessed spirit shot is
  `BlessedSpiritShot`.
- An automatic shot is used before each attack of the character, while it has one. The first one is charged when the character is loaded, as the
  reference's recharge does.
- A bow takes one arrow for each shot, a crossbow one bolt. Without one, the attack is refused, as the reference's attack is.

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

- The enchant functions and the enchant skills (M9b).
- The attribute bonuses of the armour sets, which need the attribute functions.
- The fishing shot: the port has no fishing, so the handler is refused.
- The warehouse, the freight, the refund and the elemental attributes (M9b).
- The client check: no client has equipped an item or fired a shot in the port.
- The shot count per attack is the weapon's datapack attribute, as the port reads it. The reference's handler is the source to confirm it against when a
  client run is possible.
