# Licence rewrite

`PLAN.md` (Licensing) records the decision of 2026-11-03: option (b), a rewrite that keeps the repository MIT where the reference file it was written
from carries the GNU General Public License, version 3, instead of the MIT header the L2jMobius sources otherwise carry. This page tracks that rewrite.
The list is by header, not a legal review: a rewrite from the behaviour does not give a clean room, because the port was written from these files, so what
it can show is that the structure is the port's own and that the behaviour matches the tests. Whether that is enough is for a lawyer to judge
(`PLAN.md`, Licensing).

## The method

For each file:

1. Read the behaviour from `ref:docs/` and the datapack where they describe it, and from a run of the Java oracle where they do not.
2. Write the C# around the port's own abstractions: the class and method names, the data it reads, and the tests that pin it. Do not translate the Java
   class's layout, its helpers or its ordering.
3. Keep the behaviour tests green, and add a case that pins the behaviour the Java file was the only source for.
4. Change the header from `Ported from …` to `Reimplemented from the behaviour of …`, and record the file in `NOTICE` as MIT with that provenance.
5. Change no other file's behaviour. A rewrite that needs a behaviour change is two changes, and the change goes in its own commit.

## The measured scope

Measured on 2026-11-03 by reading every `Ported from` header under `src/` and checking the header of the named reference file:

- **77 reference sources** carry the GPL header and are named by a port file.
- **90 port files** cite at least one of them. (The plan's earlier figure, 68 files and 56 sources, was measured before M9b, M10a and M13 added their
  files and before the admin, zone and effect files were counted by their `Ported from` list.)
- The rest of the port cites MIT sources or none.

A file whose only tie to the GPL source is a name, a constant or an enum value dictated by the client protocol or the datapack contains no expressive code
to rewrite. Those files still carry the citation until they are reviewed; the review changes their provenance note, not their code. They are marked
"fact" below and are the cheapest part of the work.

## Status

| Port file | Reference source(s) that are GPL | Kind | Status |
|---|---|---|---|
| `src/L2.GameServer/Stats/ArmorSetFunc.cs` | `mechanics/stats/functions/formulas/FuncArmorSet.java` | behaviour | Rewritten: the set lookup is `PlayerInventory.ArmorSetBonus`, the function is an adapter |
| `src/L2.GameServer/Stats/HennaFunc.cs` | `mechanics/stats/functions/formulas/FuncHenna.java` | behaviour | Rewritten: the bonus is `PlayerHennas.HennaBonus`, the function is an adapter |
| `src/L2.GameServer/Actors/CreatureNotices.cs` | `mechanics/events/Containers.java` and the damage notice holders | fact | Pending review |
| `src/L2.GameServer/Actors/Servitor.cs` | `entity/actor/instance/Servitor.java` | behaviour | Pending |
| `src/L2.GameServer/Administration/AdminAnnounce.cs` | `handlers/chat/commands/admin/AdminAnnouncements.java` | behaviour | Pending |
| `src/L2.GameServer/Administration/AdminGmSpeed.cs` | `handlers/chat/commands/admin/AdminGmSpeed.java` | behaviour | Pending (header already says behaviour only) |
| `src/L2.GameServer/Administration/AdminHtml.cs` | `handlers/chat/commands/admin/AdminHtml.java` | behaviour | Pending |
| `src/L2.GameServer/Administration/AdminHtmlCommand.cs` | `handlers/chat/commands/admin/AdminHtml.java` | behaviour | Pending |
| `src/L2.GameServer/Administration/AdminInstance.cs` | `handlers/chat/commands/admin/AdminInstance.java` | behaviour | Pending (header says behaviour only) |
| `src/L2.GameServer/Administration/AdminServerInfo.cs` | `handlers/chat/commands/admin/AdminServerInfo.java` | behaviour | Pending (header says behaviour only) |
| `src/L2.GameServer/Administration/AdminSummon.cs` | `handlers/chat/commands/admin/AdminSummon.java` | behaviour | Pending (header says behaviour only) |
| `src/L2.GameServer/Clients/GameClient.cs` | `network/GameClient.java` | behaviour | Pending |
| `src/L2.GameServer/Clients/EnterWorldSetupPackets.cs`, `GameClientSetup.cs` | `clientpackets/{RequestManorList,RequestKeyMapping,RequestAllFortressInfo,RequestSaveInventoryOrder}.java`, `serverpackets/{ExSendManorList,ExShowFortressInfo}.java` | behaviour | Written as a rewrite on 2026-11-04 (header `Reimplemented from the behaviour of`); the bag order lives in `PlayerInventory.ApplyBagOrder`, pinned by `EnterWorldSetupPacketTests` |
| `src/L2.GameServer/Clients/GameClientFreight.cs` | `handlers/bypass/npc/Freight.java` and the package packets | behaviour | Pending (GPL header already) |
| `src/L2.GameServer/Data/ArmorSets.cs` | `data/xml/ArmorSetData.java` | behaviour | Pending |
| `src/L2.GameServer/Data/BaseStatBonus.cs` | `mechanics/stats/BaseStat.java` | fact | Pending review |
| `src/L2.GameServer/Data/CategoryData.cs` | `data/xml/CategoryData.java` | behaviour | Pending |
| `src/L2.GameServer/Data/CreatureRace.cs` | `entity/actor/enums/creature/Race.java` | fact | Pending review |
| `src/L2.GameServer/Data/EnchantHpBonuses.cs` | `data/xml/EnchantItemHPBonusData.java` | behaviour | Pending |
| `src/L2.GameServer/Data/EnchantItemData.cs` | `data/xml/EnchantItemData.java` | behaviour | Pending |
| `src/L2.GameServer/Data/EnchantItemGroups.cs` | `data/xml/EnchantItemGroupsData.java` | behaviour | Pending |
| `src/L2.GameServer/Data/EnchantSkillGroups.cs` | `data/xml/EnchantSkillGroupsData.java` | behaviour | Pending |
| `src/L2.GameServer/Data/HitConditionBonus.cs` | `data/xml/HitConditionBonusData.java` | behaviour | Pending |
| `src/L2.GameServer/Data/PetTemplates.cs` | `data/xml/PetDataTable.java` | behaviour | Pending |
| `src/L2.GameServer/Data/PlayerBaseStats.cs` | `entity/actor/templates/PlayerTemplate.java` | behaviour | Pending |
| `src/L2.GameServer/Data/Race.cs` | `entity/actor/enums/creature/Race.java` | fact | Pending review |
| `src/L2.GameServer/Documents/EffectScope.cs` | `mechanics/skill/EffectScope.java` | fact | Pending review |
| `src/L2.GameServer/Documents/FuncTemplate.cs` | `mechanics/stats/functions/FuncTemplate.java` | fact | Pending review |
| `src/L2.GameServer/Documents/IEnchantSkillGroups.cs` | `data/xml/EnchantSkillGroupsData.java` | fact | Pending review |
| `src/L2.GameServer/Documents/Registries/EffectRegistry.cs` | `handler/EffectHandler.java` | fact | Pending review |
| `src/L2.GameServer/Effects/EffectFlagKind.cs` | `mechanics/effects/EffectFlag.java` | fact | Pending review |
| `src/L2.GameServer/Effects/EffectFlagMask.cs` | `mechanics/effects/EffectFlag.java` | fact | Pending review |
| `src/L2.GameServer/Effects/EffectFuncs.cs` | `mechanics/stats/functions/AbstractFunction.java` | behaviour | Pending |
| `src/L2.GameServer/Effects/EffectHandlers.cs` | `handler/EffectHandler.java` | behaviour | Pending |
| `src/L2.GameServer/Effects/EffectType.cs` | `mechanics/effects/EffectType.java` | fact | Pending review |
| `src/L2.GameServer/Effects/Handlers/BuffEffects.cs` | `handlers/skill/effects/Buff.java` | behaviour | Pending |
| `src/L2.GameServer/Effects/Handlers/ControlEffects.cs` | `handlers/skill/effects/Root.java` | behaviour | Pending |
| `src/L2.GameServer/Effects/Handlers/HealEffects.cs` | `handlers/skill/effects/Heal.java` | behaviour | Pending |
| `src/L2.GameServer/Effects/Handlers/RecoveryEffects.cs` | `handlers/skill/effects/Resurrection.java` | behaviour | Pending |
| `src/L2.GameServer/Effects/Handlers/SummonEffects.cs` | `handlers/skill/effects/Summon.java` | behaviour | Pending |
| `src/L2.GameServer/Effects/Handlers/TriggerEffects.cs` | `handlers/skill/effects/TriggerSkillByAvoid.java` | behaviour | Pending |
| `src/L2.GameServer/Effects/IEffectFactory.cs` | `handler/EffectHandler.java` and `handler/IHandler.java` | fact | Pending review |
| `src/L2.GameServer/Groups/Party.cs` | `entity/groups/Party.java`, `AbstractPlayerGroup.java` | behaviour | Pending |
| `src/L2.GameServer/Groups/PartyDistributionType.cs` | `entity/groups/PartyDistributionType.java` | fact | Pending review |
| `src/L2.GameServer/Groups/PartyRewards.cs` | `entity/groups/Party.java` | behaviour | Pending |
| `src/L2.GameServer/Groups/PartyScope.cs` | `entity/groups/AbstractPlayerGroup.java` | behaviour | Pending |
| `src/L2.GameServer/Handlers/HandlerRegistry.cs` | `handler/IHandler.java` | fact | Pending review |
| `src/L2.GameServer/Instances/InstanceWorld.cs` | `entity/instancezone/Instance.java` | behaviour | Pending |
| `src/L2.GameServer/Items/ArmorSetRules.cs` | `data/xml/ArmorSetData.java` | behaviour | Pending |
| `src/L2.GameServer/Items/Handlers/Calculator.cs` | `handlers/items/Calculator.java` | behaviour | Pending (GPL header already) |
| `src/L2.GameServer/Items/ItemActionType.cs` | `entity/item/type/ActionType.java` | fact | Pending review |
| `src/L2.GameServer/Items/ItemContainer.cs` | `entity/itemcontainer/ItemContainer.java` | behaviour | Pending |
| `src/L2.GameServer/Items/ItemGrade.cs` | `entity/item/type/CrystalType.java` | fact | Pending review |
| `src/L2.GameServer/Items/WeaponType.cs` | `entity/item/type/WeaponType.java` | fact | Pending review |
| `src/L2.GameServer/Security/SecondaryAuthConfig.cs` | `data/xml/SecondaryAuthData.java` | behaviour | Pending |
| `src/L2.GameServer/Security/SecondaryAuthStore.cs` | `data/xml/SecondaryAuthData.java` | behaviour | Pending |
| `src/L2.GameServer/Security/SecondaryPasswordAuth.cs` | `security/SecondaryPasswordAuth.java` | behaviour | Pending |
| `src/L2.GameServer/Skills/AffectObject.cs` | `mechanics/skill/targets/AffectObject.java` | fact | Pending review |
| `src/L2.GameServer/Skills/AffectScope.cs` | `mechanics/skill/targets/AffectScope.java` | fact | Pending review |
| `src/L2.GameServer/Skills/SkillConditions.cs` | `mechanics/conditions/Condition.java` | behaviour | Pending |
| `src/L2.GameServer/Skills/SkillOperateType.cs` | `mechanics/skill/SkillOperateType.java` | fact | Pending review |
| `src/L2.GameServer/Skills/TargetType.cs` | `mechanics/skill/targets/TargetType.java` | fact | Pending review |
| `src/L2.GameServer/Skills/Targets/AreaTargets.cs` | `handlers/skill/targets/Area.java` | behaviour | Pending |
| `src/L2.GameServer/Skills/Targets/ClanTargets.cs` | `handlers/skill/targets/Clan.java` | behaviour | Pending |
| `src/L2.GameServer/Skills/Targets/CorpseTargets.cs` | `handlers/skill/targets/CorpseMob.java` | behaviour | Pending |
| `src/L2.GameServer/Skills/Targets/ITargetTypeHandler.cs` | `handler/ITargetTypeHandler.java` | fact | Pending review |
| `src/L2.GameServer/Skills/Targets/PartyTargets.cs` | `handlers/skill/targets/Party.java` | behaviour | Pending |
| `src/L2.GameServer/Skills/Targets/SingleTargets.cs` | `handlers/skill/targets/Self.java` | behaviour | Pending |
| `src/L2.GameServer/Skills/Targets/SummonTargets.cs` | `handlers/skill/targets/Pet.java` | behaviour | Pending |
| `src/L2.GameServer/Skills/Targets/TargetHandlers.cs` | `handler/TargetHandler.java` | behaviour | Pending |
| `src/L2.GameServer/Stats/AttackPosition.cs` | `mechanics/stats/Stat.java` and the position formula | fact | Pending review |
| `src/L2.GameServer/Stats/CombatTables.cs` | `mechanics/stats/Stat.java` | fact | Pending review |
| `src/L2.GameServer/Stats/CreatureBaseStats.cs` | `entity/actor/templates/CreatureTemplate.java` | behaviour | Pending |
| `src/L2.GameServer/Stats/Stat.cs` | `mechanics/stats/Stat.java` | fact | Pending review |
| `src/L2.GameServer/Stats/StatFunc.cs` | `mechanics/stats/functions/AbstractFunction.java` | behaviour | Pending |
| `src/L2.GameServer/Stats/TraitType.cs` | `mechanics/stats/TraitType.java` | fact | Pending review |
| `src/L2.GameServer/Summons/SummonTaskManager.cs` | `entity/actor/instance/Servitor.java` (the life and item timers) | behaviour | Pending |
| `src/L2.GameServer/World/WorldNotices.cs` | `mechanics/events/Containers.java` | fact | Pending review |
| `src/L2.GameServer/Zones/Forms/ZoneForm.cs` | `entity/zone/ZoneForm.java` | behaviour | Pending |
| `src/L2.GameServer/Zones/Types/BossZone.cs` | `entity/zone/type/BossZone.java` | behaviour | Pending |
| `src/L2.GameServer/Zones/Types/DamageZone.cs` | `entity/zone/type/DamageZone.java` | behaviour | Pending |
| `src/L2.GameServer/Zones/Types/EffectZone.cs` | `entity/zone/type/EffectZone.java` | behaviour | Pending |
| `src/L2.GameServer/Zones/Types/FlagZones.cs` | `entity/zone/type/{PeaceZone,TownZone}.java` | behaviour | Pending |
| `src/L2.GameServer/Zones/Types/PeaceZone.cs` | `entity/zone/type/PeaceZone.java` | behaviour | Pending |
| `src/L2.GameServer/Zones/Types/RespawnZone.cs` | `entity/zone/type/RespawnZone.java` | behaviour | Pending |
| `src/L2.GameServer/Zones/Types/TownAndArenaZones.cs` | `entity/zone/type/TownZone.java` | behaviour | Pending |
| `src/L2.GameServer/Zones/ZoneId.cs` | `entity/zone/ZoneId.java` | fact | Pending review |
| `src/L2.GameServer/Zones/ZoneTaskManager.cs` | `entity/zone/type/EffectZone.java` | behaviour | Pending |
| `src/L2.GameServer/Zones/ZoneTimer.cs` | `entity/zone/type/EffectZone.java` | behaviour | Pending |
| `src/L2.GameServer/Zones/ZoneType.cs` | `entity/zone/ZoneType.java` | behaviour | Pending |
| `src/L2.Network/Link/LinkProtocol.cs` | `loginserver/network/gameserverpackets/send/LoginServerFail.java` | fact | Pending review |

The list is regenerated with the two commands the `Ported from` headers allow:

```
grep -rhoE "(java|ref:java|dist)/[A-Za-z0-9_./-]+\.java" src --include=*.cs | sed 's#^ref:##' | sort -u
# then, in the reference tree, check each file's first 60 lines for "GNU General Public License"
```

## Order of work

1. **The facts** (the "fact" rows): review the provenance note, and change it only where the C# holds no structure from the Java file. No behaviour test is
   needed beyond the existing loaders, because the names and values are fixed by the datapack and the protocol.
2. **The zones**: the shapes, the ten types, the timers and the manager. They are self-contained, the datapack XML is their spec, and `ZonesTests` and
   `ZoneManagerTests` pin them.
3. **The item containers and the stat functions**: `ItemContainer`, `StatFunc`, `EffectFuncs`, the enchant data tables. Their behaviour is pinned by the
   M9a/M9b tests.
4. **The effect and target handlers**: the nine effect files and the six target files the plan names. They are pinned by the M6d and M11 tests and by the
   trainer's runs, and they are the riskiest, so they come after the parity test can be rerun.
5. **The remaining behaviour files**: the party, the instance, the servitors, the secondary password, the freight, the admin commands and `GameClient`.

Each batch is committed on its own, with the header and `NOTICE` change in the same commit as the code.
