# Data layer

The data layer reads the trimmed datapack in `data/` into the records the game half uses. PLAN.md splits it into two steps: M4a is the XML
dialect (the reader, the func and effect and condition parser, and the skill and item documents), and M4b is the registries. Both are in code.
The M4 exit criterion is tested by `DatapackRegistryTests`, which runs against the trimmed datapack.

## Reading an XML file

`L2.Commons.Xml.DatapackXml.Load(path)` is the port of the parse step of the reference's `IXmlReader.parseFile`. A file whose root element names an
XSD in its `xsi:noNamespaceSchemaLocation` is checked against that schema. The name is resolved next to the file, so the `../../xsd/items.xsd`
that the item files name resolves from `data/stats/items/`. A file that names no schema is loaded unchecked, as in the reference.

- Each schema is compiled once per process and shared by every file that names it.
- The reference logs a validation error and goes on with the file. The port refuses the file with `InvalidDataException`, which lists up to ten
  errors with their line and column. A default would hide a broken datapack, and the datapack's schemas are the authority for its values.
- A file that is not well-formed XML raises `XmlException`.

All 731 datapack files that name a schema pass. `DatapackSchemaTests` checks them on every run.

## Reading attributes

`L2.Commons.Xml.XmlElementExtensions` provides `StringAttribute`, `IntAttribute`, `LongAttribute`, `DoubleAttribute`, `BoolAttribute` and
`EnumAttribute<T>`. Each comes in two forms: the required form throws when the attribute is absent, and the form with a default returns the default.
A present attribute that does not read as its type always throws. Differences from the reference's `parse*` helpers:

- An enum name must match a member exactly. The reference returns the default for an unknown name.
- A boolean is `true`, `false`, `1` or `0`. The reference's `Boolean.valueOf` reads any other text as false.
- An error names the file, the line and the element, for example
  `data/stats/items/00100-00199.xml, line 12, element <item>: the attribute id has the value 'abc', which is not an integer.`

## The dialect (`L2.GameServer.Documents.DocumentBase`)

The skill and item documents share one reader, which is the port of the reference's `DocumentBase`. Its forms are these.

- **Tables.** `<table name="#power">10 20 30</table>` defines a table, and `#power` stands for its entry at the level being read. A table reference is
  resolved for each item of a value that holds separators, so `npcIdRadius="#npcId,150,false"` reads its first item from the table. A table read
  where no level applies (a condition of an item) is an error, as the reference's `getValue` is.
- **Values.** `<set name="x" val="..."/>` and an element with text (`<reuseDelay>3000</reuseDelay>`) set one value each. A `levelValues="40 45 50"`
  attribute gives one value per base level, and `subLevelNValues` the same for enchant route N.
- **Parameters.** The `param` attributes and the child elements of an effect. A child with `value level="N"` children is a level table, and the
  skill's level picks its entry.
- **Funcs.** `add`, `sub`, `mul`, `div`, `set`, `share`, `enchant` and `enchanthp`, with a `stat`, a `val` (or a `value` child, or the text) and an
  optional `order`. Only an effect takes a func; a func written in a skill's own block is an error, which the reference would have dropped silently.
  The stat is kept as its XML name; `StatNames` (M5) resolves it to the `Stat` enum.
- **Effects.** `<effect name="...">`. The name may be a table reference (`#effectname1` in one file resolves to `Buff Buff Buff Buff Stun`). The
  attributes are kept with their table references resolved. A `RestorationRandom` keeps its items, grouped by chance, for the skill's level.
- **Conditions.** `and`, `or` and `not` hold other conditions. `player`, `target`, `using` and `game` hold attribute checks, one per attribute,
  joined with and. A check keeps the attribute's name as written and its value with table references resolved. Names are matched without regard
  to case, as the reference lower-cases them. The check's meaning is decided by the condition registry, not here.
- **Condition blocks.** A `conditions` element holds the condition and its message: `msg` is the text, and `msgId` a system message id, with
  `addName` asking for the name to be added when the id is above zero.

## Skills (`SkillDocument`)

One file of `data/stats/skills` gives a `SkillDefinition` for each `skill` element, with one `SkillTemplate` for each level. The levels are these.

- The base levels 1 to `levels`, and then the enchant levels of each route the `enchantGroupN` attributes name. Route N numbers its levels from
  `N*100 + 1`, so route 1 is 101, 102 and so on, and route 2 is 201. The number of levels a route adds is the number of steps of its enchant
  group in `data/EnchantSkillGroups.xml`.
- Each level holds its set (`skill_id`, `level`, `name` and the values), its conditions and its effects by scope. A plain `effects` block goes to
  `Passive` when the skill's `operateType` is `P`, and to `General` otherwise. `startEffects`, `channelingEffects`, `pveEffects`, `pvpEffects`,
  `endEffects` and `selfEffects` go to their scopes.
- An enchant level that has none of a block (`enchantNeffects`, `enchantNconditions` and so on) takes that block from the last base level, with its
  own level number for the values it reads. This is the reference's rule.

The datapack has 8,136 skills in its base files and 8 more in `skills/custom`, which `CustomSkillsLoad` reads. The base count is the figure PLAN.md
gives. Custom levels replace base levels with the same skill id and level.

## Items (`ItemDocument`)

One file of `data/stats/items` gives an `ItemDefinition` for each `item` element: its id, name, class (`Weapon`, `Armor` or `EtcItem`), its set,
its funcs, its condition blocks and its capsule items.

- The set holds `item_id`, `name`, the values of the item and, from its `skills` block, the skill keys: `item_skill` (the normal skills, joined with
  `;`), `enchant4_skill`, `unequip_skill`, `oncrit_skill` with `oncrit_chance`, and `onmagic_skill` with `onmagic_chance`.
- A `stats` block gives funcs. `set` for `pAtk`, `pAtkSpd`, `pAtkRange`, `critRate`, `mAtk`, `sDef` and `rShld`; `add` for `accCombat`, `rEvas`,
  `randomDamage`, `pDef`, `mDef`, `maxMp` and the six elemental powers and resistances; `mul` for `magicSuccRes`. The datapack uses 21 of these
  names. A stat name outside the table gives no func.
- After a `stats` block, the item gets its enchant funcs unless it has one already. A weapon gets `enchant` on `pAtk` and on `mAtk`. A shield (its
  `armor_type` is `SHIELD`, or it has none and is worn on `lhand`) gets `sDef`. An accessory (a ring, an earring, a necklace or a bracelet) gets
  `mDef`. Any other armour gets `pDef`. These rules are the reference's Armor and Weapon constructors and its DocumentItem.
- A `set` or `table` after the item has been created is refused, because the reference would have changed a value the item had already read.

`L2.GameServer.Items.ItemTemplates` is the item layer's view. It reads the item files through `ItemDocument` and keeps the id, name, class and body
part. It also applies the custom items: the base files are read first, then `stats/items/custom` when `CustomItemsLoad` is on, and a custom
definition replaces the base one with the same id. `custom/wyvern_item.xml` holds item 50000, which only the custom files define.

## Registries (M4b)

`L2.GameServer.Data.DatapackRegistries` holds the registries that M4b builds. Each is read the first time it is asked for. `GameData.Load` gives
it the datapack's `data` directory and the custom switches of `General.ini`.

| Registry | Source | Count | Notes |
|---|---|---|---|
| Items (`ItemTemplates`) | `stats/items`, and `custom/` when `CustomItemsLoad` | 19,200 | Distinct ids. See the figures below. |
| Skill levels (`SkillRegistry`) | `stats/skills`, and `custom/` when `CustomSkillsLoad` | 65,965 levels, 8,144 skills | Keyed by skill id and level. |
| Enchant groups (`EnchantSkillGroups`) | `EnchantSkillGroups.xml` | by group | A group id written twice adds its steps. |
| NPC templates (`NpcTemplates`) | `stats/npcs`, and `custom/` when `CustomNpcData` | 5,310 | Keyed by id. |
| Hennas (`Hennas`) | `stats/hennaList.xml` | 180 | Keyed by dye id. |
| Pets (`PetTemplates`) | `stats/pets` | 49 | Keyed by NPC id. |
| Armour sets (`ArmorSets`) | `stats/armorsets` | 204 | Keyed by set id. |
| Categories (`CategoryData`) | `CategoryData.xml` | 170 | Keyed by name. |
| Skill trees (`SkillTrees`) | `SkillLearn.xml` | 228 | Keyed by trainer NPC id. |
| Class skill trees (`ClassSkillTrees`) | `stats/players/skillTrees/**` (the `classSkillTree` files) | 89 classes, 14,940 entries, 184 of them `autoGet`, and the trainers' `learnedByNpc` entries | Keyed by class id. Read for M8 and M10a: the `autoGet` and the `learnedByNpc` entries are taught at creation, to the highest level the character's level allows (`ClassSkillLearning`). The other trees (pledge, fishing, transform) are not read yet. |

The player templates, the class list, the experience table, the level-up rows, the attribute bonuses and the starting equipment were read before
M4 and are unchanged. The registries keep the element of each record (`Source`). The typed readers that use the fields, such as the NPC stats
(M5, read by `NpcBaseStats`, and M7 for the AI), the pet levels (M10b), the armour set bonuses (M9a) and the skill-learning rules (M6a), come with
their milestones. The henna attributes, fees and classes are read by `Hennas` for M9b.

The overlay rule is the same for every registry that has a custom folder. The base files are read first, and a key that two base files define is an
error. Then the custom files are read, and a custom definition replaces the base one with the same key. Two custom files may not define the same key.
The reference's maps behave the same way: a later definition replaces an earlier one.

### Effect and condition names

`EffectRegistry` holds the 165 names of the reference's effect handlers, which are the simple names of its handler classes. The reference keys its
handler map by name, case-sensitively, and drops an effect whose name it does not hold, with a warning. The datapack uses 161 of the names; the other
four (`ApplySkillEffects`, `BlockAction`, `CpHealOverTime` and `EnlargeAbnormalSlot`) are used by no datapack file.

`EffectCatalogue` (M6a) holds the static part of each of those handlers: its type, its flags, and whether it is instant. The handlers are in waves; the
first three waves of M6d, 53 of them, are in `EffectHandlers`, and the other 112 are stubs. See [skills-effects-conditions.md](skills-effects-conditions.md).

`ConditionRegistry` holds the 91 attribute names of the reference's condition switches, by element: 64 for `player`, 19 for `target`, 5 for `using` and
3 for `game`. Matching is case-insensitive, as the reference's `toLowerCase` makes it.

An entry is a name and nothing more: which names have a handler is the table of the effects (`EffectHandlers`, M6d) and of the conditions
(`SkillConditions`, M6d), so a name without a handler is a stub. A stub resolves its name and the datapack's check or effect is read, and it throws
when it is used. The registry test reports every name the datapack uses that is not in the table, so a name missing from the table is a failing
test, not a silent drop.

## The counts, and two figures of the plan

`DatapackRegistryTests` asserts the counts above. Each one is also checked against the files with `grep`, except the level count, which is the
port's own count and moves only when the datapack does.

- PLAN.md gives 8,136 skills. That is the count of the base files, and the test checks it (`The_base_skill_files_hold_the_8136_skills_the_plan_counts`).
- PLAN.md gives 20,892 items. The datapack holds 19,200 distinct items: 19,199 in the base files and one, `50000`, in `custom/`. The files hold 19,204
  item definitions at the top level, and `custom/` redefines four of them (733, 6593, 6594 and 6595). The 20,892 figure is not reproduced; the
  files hold 20,897 `item` elements in all, and 1,693 of those are inside `capsuled_items` and do not define an item. PLAN.md should be corrected.

## Deviations from the reference

- The reference logs a broken element and goes on. The port refuses the file or the item, with its location in the message.
- A `conditions` block is read wherever it is among the children of its effects block. The reference reads it only as the first node, and so loses
  it after whitespace. No effects block in the datapack holds one.
- A func written in a skill's own block is an error. The reference attaches nothing and says nothing.
- An NPC with no `name` gets an empty name, as the reference's null name. Its `type` defaults to `Folk` and its `level` to 85, as in `NpcData`.
- Values are kept as the datapack's text, not as the reference's typed objects. A reader that needs a number parses it, so the condition values
  (`Integer.decode` in the reference, which reads hexadecimal and octal) are read when their handler lands.
- The custom switches are read from `General.ini`. When a caller gives no switches, the shipped values are used, which are all on.

## Still open

- The Stat enum of M5 is in place (`StatNames`); funcs keep their XML stat names and the datapack test checks that each one resolves.
- The enchant item data (`EnchantItem*.xml`) is M9b, and it is not loaded.
- The typed readers of the element records named above, and the stub waves of M6d.

## Tests

- `L2.Commons.Tests`: `DatapackXmlTests` and `XmlElementExtensionsTests`, on small files.
- `L2.GameServer.Tests/Documents`: `SkillDocumentTests` and `ItemDocumentTests`, on small files written to a temporary directory. They cover the
  tables, the levels, the enchant routes, the scopes, the conditions, the funcs, the restorations and the refusals.
- `L2.GameServer.Tests/Data`: `DatapackOverlayTests`, for the overlay, the enchant group merge, the switches and the case rules of the registries.
- `L2.Integration.Tests/Datapack`: `DatapackSchemaTests` (every file that names a schema), `SkillDocumentTests` and `ItemDocumentTests` (every file
  reads), and `DatapackRegistryTests` (the counts, the trainer's roster, and every effect and condition name).
