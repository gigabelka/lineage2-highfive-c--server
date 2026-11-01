# Datapack trim

`data/` holds the trimmed datapack. It is copied from the reference tree (`dist/game/data`, read only) under the rules in
`PLAN.md`, *Datapack trim*, with the decisions below. The files are tracked in git: they are in commit `e099a85` on `m3-game-world`,
which is on `origin`. The storage choice (plain commit or Git LFS, about 53 MB) is still open, and it is the reason the files were not meant
to be committed yet.

## Copied as they are

- `stats/items`, `stats/skills`, `stats/pets`, `stats/armorsets` (whole directories)
- `stats/statBonus.xml`, `stats/hitConditionBonus.xml`, `stats/enchantHPBonus.xml`
- `PetSkillData.xml`, `EnchantItemData.xml`, `EnchantItemGroups.xml`, `EnchantItemOptions.xml`, `EnchantSkillGroups.xml`,
  `LevelUpCrystalData.xml`
- `stats/players/experience.xml`, `experienceLoss.xml`, `initialShortcuts.xml`
- `html/admin`, `html/common`, `xsd/`
- `servername.xsd`, beside `servername.xml`. The reference keeps it in `dist/login/data`, not in `xsd/`, and the loader needs it next to the file
  it checks (see [data-layer.md](data-layer.md)).
- `mapregion/` without `kamael_town.xml` (27 files)

## Filtered

- **NPC templates.** Top-level `npc` elements whose `type` is `Monster`, `RaidBoss`, `GrandBoss`, `Guard`, `Pet`, `BabyPet` or
  `Servitor`. A template that a kept template names in `<minions>` is kept as well: two `Folk` "Garden Guard" templates
  (25529, 25530) are minions of the raid boss 25528. Files with no kept template are not written.
- **Zones.** Top-level `zone` elements of the types `PeaceZone`, `ArenaZone`, `NoPvPZone`, `TownZone`, `DamageZone`,
  `EffectZone`, `ConditionZone`, `NoRestartZone`, `BossZone` and `RespawnZone`. Removed on top of that: the 20 `PeaceZone`
  entries whose name contains `giran` (all in `zones/peace.xml`) and the `TownZone` 11020 (Giran Castle Town). Files with no
  kept zone are not written.
- **Kamael (class ids 123 to 136).**
  - `stats/players/classList.xml` and `initialEquipment.xml` lose their elements (14 classes, 2 equipment blocks) and the
    `Kamael` comments.
  - `stats/players/skillTrees/**` and `templates/**` lose the 28 files that define a Kamael class (14 classes in each).
  - `hennaList.xml` loses the Kamael `<classId>` lines (1008).
  - `SkillLearn.xml` loses the Kamael `<classId>` lines (204); the 28 `<npc>` blocks left with no class are dropped.
  - `CategoryData.xml` loses the Kamael `<id>` lines (212); the 10 category groups left with no id are dropped:
    `KAMAEL_ALL_CLASS`, `KAMAEL_FIRST_CLASS_GROUP`, `KAMAEL_SECOND_CLASS_GROUP`, `KAMAEL_THIRD_CLASS_GROUP`,
    `KAMAEL_FOURTH_CLASS_GROUP`, `KAMAEL_MALE_MAIN_OCCUPATION`, `KAMAEL_FEMALE_MAIN_OCCUPATION`, `SUB_GROUP_KAMAEL`,
    `RECOM_KAMAEL_GROUP`, `SUBCLASS_KAMAEL`.
  - Kept on purpose: `race="KAMAEL"` restrictions, the `KAMAEL_SPECIAL` and `LIFE_FORCE_KAMAEL` abnormal types, and the
    `EXCEPT_KAMAEL_GROUP` category.

Not copied: `spawns/`, `scripts/`, `lang/`, `instances/`, `multisell/`, `buylists/`, `teleporters/`, `augmentation/`,
`transformations/`, `cubics/`, `fishing/`, `geodata/`, `Doors.xml`, `Routes.xml`, `Recipes.xml`, `karmaLoss.xml`, and the
top-level XML files that `PLAN.md` does not list.

Copied for M9b: `ElementalAttributeData.xml`, the 30 items that bestow an elemental attribute, which the elemental attributes of the
item layer read. Its XSD was already in `data/xsd/`.

## Counts

| Part | Result |
|---|---|
| NPC templates | 5,310: Monster 3,799, Pet 851, Guard 184, RaidBoss 344, Servitor 93, GrandBoss 26, BabyPet 11, Folk 2 (minions) |
| Zones | 1,727: ConditionZone 1,081, EffectZone 220, RespawnZone 147, NoRestartZone 80, PeaceZone 101, TownZone 21, DamageZone 36, NoPvPZone 16, ArenaZone 17, BossZone 8 |
| Size | `stats/items` 14.3 MB, `stats/skills` 14.1 MB, `stats/npcs` 16.6 MB, `stats/players` 3.3 MB, `zones` 0.7 MB, `mapregion` 0.1 MB; 54 MB in total |

## Checks

- The trainer roster 20583 to 20587, 22029 and 22030 is present, and each is a `Monster`.
- Every `<npc id>` named in a kept template's `<minions>` resolves to a kept template.
- The sandbox point (82512, 148649, -3495) lies inside no loaded `PeaceZone`: each `PeaceZone` polygon was tested with its
  Z range.
- No `PeaceZone` named `giran` remains, and no `TownZone` with id 11020.
- No class id 123 to 136 remains in `data/`, in the `classId` attributes, the `<classId>` children or the `CategoryData` ids.
- Every XML file in `data/` nests and closes its tags correctly. This is a tag scan, not an XSD validation.
- `dotnet build L2.sln -warnaserror` passes, and so do the tests that do not need a database.

## Open

- The trim was done by a one-off script outside the repository. Before the data is committed, the script should be kept in the
  repository or ported, so the trim can be run again when the reference changes.
- The rules here are the ones applied. A loader that expects a different set (for example a Kamael entry of another file) will show up as
  a test failure in M4.
