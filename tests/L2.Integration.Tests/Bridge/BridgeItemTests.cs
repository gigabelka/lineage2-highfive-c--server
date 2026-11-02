using FluentAssertions;
using L2.GameServer.Characters;
using L2.GameServer.Items;
using L2Env.V1;
using Xunit;

namespace L2.Integration.Tests.Bridge;

/// <summary>
/// The items of an agent through the wire (M9a): the grants a request hands out, the equip action, the automatic shots that the first attack uses, and the
/// consumables that a reset gives back. The weapon is a D-grade sword of the datapack, so the D-grade soulshot matches it.
/// </summary>
public sealed class BridgeItemTests
{
    private const int ArenaX = 72300;
    private const int ArenaY = 81100;
    private const int ArenaZ = -3474;

    /// <summary>A D-grade sword of the datapack, which is not the starting sword of the fighter class.</summary>
    private const int DGradeSword = 69;

    /// <summary>The D-grade soulshot of the datapack.</summary>
    private const int DGradeSoulshot = 1463;

    /// <summary>The wooden arrow of the datapack, which the bow takes.</summary>
    private const int WoodenArrow = 17;

    [Fact]
    public async Task An_agent_granted_items_comes_up_with_the_weapon_worn_and_its_shots_and_arrows_kept()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });
        var created = await client.CreateAgentAsync(Armed("Armed", instance.InstanceId, new[]
        {
            new ItemGrant { ItemId = DGradeSword, Count = 1, Equip = true },
            new ItemGrant { ItemId = DGradeSoulshot, Count = 20, AutoShot = true },
            new ItemGrant { ItemId = WoodenArrow, Count = 50, Consumable = true },
        }));

        var self = created.Obs.Self;
        self.WeaponItemId.Should().Be(DGradeSword, "the granted sword is put on");
        self.Items.Should().Contain(item => item.ItemId == DGradeSword && item.Slot == Paperdoll.RightHand, "it is in the right hand");
        self.Items.Should().Contain(item => item.ItemId == DGradeSoulshot && item.Count == 18,
            "the automatic shots are carried, and the first charge is spent at once, two shots as the sword's datapack says");
        self.Items.Should().Contain(item => item.ItemId == WoodenArrow && item.Count == 50, "the consumables are carried");
        self.Items.Where(item => item.Slot >= 0).Should().NotBeEmpty("the worn items carry their paperdoll slot");
        self.Items.Where(item => item.ItemId == DGradeSoulshot).Should().OnlyContain(item => item.Slot == -1, "a carried item has no slot");
    }

    [Fact]
    public async Task An_equip_action_puts_on_a_carried_item_and_an_item_not_carried_is_counted_as_failed()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });
        var agent = (await client.CreateAgentAsync(Armed("Equipper", instance.InstanceId, new[] { new ItemGrant { ItemId = DGradeSword, Count = 1 } }))).AgentId;

        var equipped = await client.StepAsync(new StepRequest
        {
            TickMs = 100,
            Actions =
            {
                new AgentAction { AgentId = agent, EquipItem = new EquipItem { ItemId = DGradeSword } },
                new AgentAction { AgentId = agent, EquipItem = new EquipItem { ItemId = 999_999 } },
            },
        });

        var obs = equipped.Obs.Single(candidate => candidate.AgentId == agent);
        obs.Self.WeaponItemId.Should().Be(DGradeSword, "the carried sword is put on");
        obs.ActionsFailed.Should().Be(1, "the item the agent does not carry is refused, and counted, not thrown");
    }

    [Fact]
    public async Task The_automatic_shot_is_spent_by_the_first_attack_of_an_armed_agent()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });
        var agent = (await client.CreateAgentAsync(Armed("Shooter", instance.InstanceId, new[]
        {
            new ItemGrant { ItemId = DGradeSword, Count = 1, Equip = true },
            new ItemGrant { ItemId = DGradeSoulshot, Count = 20, AutoShot = true },
        }))).AgentId;
        var monster = await client.SpawnNpcAsync(new SpawnNpcRequest { NpcId = 20583, X = ArenaX + 30, Y = ArenaY, Z = ArenaZ, InstanceId = instance.InstanceId });

        var last = (await client.StepAsync(new StepRequest { TickMs = 100 }));
        for (var step = 0; step < 30; step++)
        {
            last = await client.StepAsync(new StepRequest
            {
                TickMs = 100,
                Actions = { new AgentAction { AgentId = agent, Attack = new Attack { TargetObjectId = monster.ObjectId } } },
            });
        }

        var shots = last.Obs.Single(obs => obs.AgentId == agent).Self.Items.Single(item => item.ItemId == DGradeSoulshot).Count;
        shots.Should().BeLessThan(20, "the attack used an automatic shot, which the sword takes one at a time");
    }

    [Fact]
    public async Task A_reset_gives_the_consumables_back_to_their_counts()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });
        var agent = (await client.CreateAgentAsync(Armed("Quiver", instance.InstanceId, new[] { new ItemGrant { ItemId = WoodenArrow, Count = 50, Consumable = true } }))).AgentId;
        var arrows = bridge.World.FindPlayer(agent)!.Inventory.FindByItemId(WoodenArrow)!;
        bridge.World.FindPlayer(agent)!.Inventory.DestroyItem(arrows, 30);

        var reset = await client.ResetAsync(new ResetRequest { AgentIds = { agent } });

        reset.Obs.Single().Self.Items.Should().Contain(item => item.ItemId == WoodenArrow && item.Count == 50, "a reset tops the consumables up to their count");
    }

    [Fact]
    public async Task A_weapon_above_the_expertise_puts_the_grade_penalty_skill_on_the_agent_and_the_observation_does_not_list_it()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });
        var created = await client.CreateAgentAsync(Armed("Graded", instance.InstanceId, new[] { new ItemGrant { ItemId = SGradeSword, Count = 1, Equip = true } }));

        var player = bridge.World.FindPlayer(created.AgentId)!;
        player.WeaponGradePenaltyLevel().Should().Be(5 - player.ExpertiseLevel, "an S sword is five grades above, less the expertise the fighter has learned by level 40");
        player.Effects.Passives.Should().Contain(buff => buff.Skill.Id == WeaponGradePenaltySkillId, "the penalty skill is applied to the character as a passive");
        created.Obs.Self.EffectSkillIds.Should().NotContain(WeaponGradePenaltySkillId, "a passive penalty is not listed as an effect the trainer can see");
    }

    [Fact]
    public async Task An_agent_carrying_more_than_its_weight_limit_gets_the_top_weight_penalty()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });
        var created = await client.CreateAgentAsync(Armed("Porter", instance.InstanceId, new[] { new ItemGrant { ItemId = DGradeSword, Count = 200 } }));

        var player = bridge.World.FindPlayer(created.AgentId)!;
        player.WeightPenaltyLevel().Should().Be(4, "two hundred swords of 1600 units each are over the limit of a fighter");
        player.Effects.Passives.Should().Contain(buff => buff.Skill.Id == WeightPenaltySkillId, "the weight penalty skill is applied to the character as a passive");
    }

    [Fact]
    public async Task A_complete_armour_set_gives_its_skills_while_all_its_pieces_are_worn()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });
        // The heavy dark crystal set of the datapack (set 39): a chest, legs, a head, gloves, feet and a shield.
        var pieces = DarkCrystalSet.Select(itemId => new ItemGrant { ItemId = itemId, Count = 1, Equip = true });
        var created = await client.CreateAgentAsync(Armed("Armoured", instance.InstanceId, pieces));

        var player = bridge.World.FindPlayer(created.AgentId)!;
        player.Effects.Passives.Select(buff => buff.Skill.Id).Should().Contain(DarkCrystalSkills, "a complete set gives its skills, and the shield's while the shield is worn");

        var shield = player.Inventory.FindByItemId(641)!;
        player.Inventory.Unequip(shield);
        player.Effects.Passives.Select(buff => buff.Skill.Id).Should().Contain(DarkCrystalSetSkills).And.NotContain(3550,
            "the shield is not a part of the set, so only its own skill goes with it");
    }

    [Fact]
    public async Task A_created_agent_whose_items_raise_its_maximum_starts_at_full_vitals()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });

        var bare = (await client.CreateAgentAsync(Tanker("Bare", instance.InstanceId, []))).Obs.Self;
        var plated = (await client.CreateAgentAsync(Tanker("Plated", instance.InstanceId,
            FullPlateSet.Select(itemId => new ItemGrant { ItemId = itemId, Count = 1, Equip = true })))).Obs.Self;

        plated.MaxHp.Should().BeGreaterThan(bare.MaxHp, "the full plate set of the datapack adds its HP bonus");
        plated.Hp.Should().Be(plated.MaxHp, "the reference hands out the items before it raises the level, so a new agent is at full vitals");
    }

    /// <summary>The pieces of the heavy dark crystal set of the datapack: a chest, legs, a head, gloves, feet and a shield.</summary>
    private static readonly int[] DarkCrystalSet = [365, 388, 512, 5765, 5777, 641];

    /// <summary>The chest, head and shield of the full plate set (23) of the datapack, which give the set's HP bonus together.</summary>
    private static readonly int[] FullPlateSet = [356, 2414, 2497];

    /// <summary>The skills of the set, the set's own and the one of its shield.</summary>
    private static readonly int[] DarkCrystalSkills = [3006, 3530, 3550];

    /// <summary>The skills of the set itself, which do not need the shield.</summary>
    private static readonly int[] DarkCrystalSetSkills = [3006, 3530];

    /// <summary>The S-grade sword of the datapack, which the fighter is penalised for at its expertise.</summary>
    private const int SGradeSword = 82;

    private const int WeaponGradePenaltySkillId = 6209;

    private const int WeightPenaltySkillId = 4270;

    /// <summary>A human knight at level 40, whose class template gives the HP the full plate set raises.</summary>
    private static CreateAgentRequest Tanker(string name, int instanceId, IEnumerable<ItemGrant> grants)
    {
        var request = Armed(name, instanceId, grants);
        request.ClassId = 4;
        return request;
    }

    private static CreateAgentRequest Armed(string name, int instanceId, IEnumerable<ItemGrant> grants)
    {
        var request = new CreateAgentRequest
        {
            Name = name,
            ClassId = 0,
            X = ArenaX,
            Y = ArenaY,
            Z = ArenaZ,
            InstanceId = instanceId,
            Level = 40,
        };
        request.Items.AddRange(grants);
        return request;
    }
}
