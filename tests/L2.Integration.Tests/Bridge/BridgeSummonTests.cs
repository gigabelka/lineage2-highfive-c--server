using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.AI;
using L2.GameServer.Characters;
using L2.GameServer.Skills;
using L2Env.V1;
using Xunit;

namespace L2.Integration.Tests.Bridge;

/// <summary>
/// The servitor of an agent through the wire (M10a): the mage summons Kat the Cat with its skill, the reagent is topped up, the servitor stays out across the
/// resets, a servitor stored by an earlier session is dropped when the agent is created again, and the commanded attack reaches the servitor. The mage is a
/// Human Wizard at level 39, the level the trainer's party is built at.
/// </summary>
public sealed class BridgeSummonTests
{
    private const int ArenaX = 72300;
    private const int ArenaY = 81100;
    private const int ArenaZ = -3474;

    /// <summary>The Human Wizard's class id.</summary>
    private const int HumanWizard = 11;

    /// <summary>Summon Kat the Cat, at the level the trainer uses.</summary>
    private const int SummonKatTheCat = 1111;

    /// <summary>The Spirit Ore that Summon Kat the Cat spends.</summary>
    private const int SpiritOre = 3031;

    /// <summary>The NPC template of Kat the Cat, which is a pet-type template of the datapack.</summary>
    private const int KatTheCatNpcId = 14114;

    /// <summary>A monster of the trainer's roster.</summary>
    private const int RosterMonster = 20583;

    /// <summary>Servitor Heal, which the mage casts on its servitor.</summary>
    private const int ServitorHeal = 1127;

    /// <summary>How long to wait for the summon's cast. A mage with no robe has Spellcraft's half casting speed, so the 15 s cast takes about 28.7 s.</summary>
    private const uint SummonCastMs = 32000;

    [Fact]
    public async Task A_mage_summons_kat_the_cat_with_the_reagent_it_is_topped_up_with_and_the_observation_reports_it()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });
        var mage = await client.CreateAgentAsync(Mage("Summoner", instance.InstanceId));
        mage.Obs.Self.Items.Should().NotContain(item => item.ItemId == SpiritOre, "the mage is given no Spirit Ore");
        mage.Obs.Skills.Select(skill => skill.SkillId).Should().Contain(SummonKatTheCat, "the class tree teaches the trainer's summon to the mage");

        var summoned = await Cast(client, mage.AgentId, SummonKatTheCat, 0, ticks: SummonCastMs);

        var self = summoned.Obs.Single().Self;
        self.ServitorObjectId.Should().BeGreaterThan(0, "the servitor is out after the cast's time");
        self.ServitorHp.Should().BeGreaterThan(0);
        self.ServitorMaxHp.Should().BeGreaterThan(0);
        self.ServitorMp.Should().BeGreaterThan(0);
        self.ServitorMaxMp.Should().BeGreaterThan(0);
        self.Items.Should().NotContain(item => item.ItemId == SpiritOre, "the two Spirit Ore the cast spends are gone again");

        var servitor = bridge.World.FindPlayer(mage.AgentId)!.Summon.Should().BeOfType<Servitor>().Subject;
        servitor.Template.Id.Should().Be(KatTheCatNpcId, "the skill's effect names Kat the Cat's template");
        servitor.ObjectId.Should().Be(self.ServitorObjectId);
        servitor.IsSpawned.Should().BeTrue();
    }

    [Fact]
    public async Task The_servitor_stays_out_across_two_resets_and_is_with_its_owner_in_the_instance()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });
        var mage = await client.CreateAgentAsync(Mage("Stayer", instance.InstanceId));
        var summoned = await Cast(client, mage.AgentId, SummonKatTheCat, 0, ticks: SummonCastMs);
        var servitorId = summoned.Obs.Single().Self.ServitorObjectId;
        servitorId.Should().BeGreaterThan(0);

        for (var reset = 0; reset < 2; reset++)
        {
            var response = await client.ResetAsync(new ResetRequest { KeepBuffs = true });
            response.Obs.Single().Self.ServitorObjectId.Should().Be(servitorId, $"the servitor is still out after reset {reset + 1}");

            var player = bridge.World.FindPlayer(mage.AgentId)!;
            player.Summon.Should().NotBeNull("the owner keeps its servitor");
            player.Summon!.ObjectId.Should().Be(servitorId);
            player.Summon.IsSpawned.Should().BeTrue();
            player.Summon.InstanceId.Should().Be(player.InstanceId, "the servitor is in the instance its owner is in");
        }
    }

    [Fact]
    public async Task A_servitor_stored_by_an_earlier_session_is_dropped_when_the_agent_is_created_again_and_the_mage_summons_again()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });
        var first = await client.CreateAgentAsync(Mage("Returning", instance.InstanceId));
        await Cast(client, first.AgentId, SummonKatTheCat, 0, ticks: SummonCastMs);

        await client.RemoveAgentAsync(new RemoveAgentRequest { AgentIds = { first.AgentId } });
        bridge.Store.SummonOf(first.AgentId).Should().NotBeNull("the servitor is saved with its owner when the agent leaves");

        var again = await client.CreateAgentAsync(Mage("Returning", instance.InstanceId));
        again.AgentId.Should().Be(first.AgentId, "the same character is loaded under the same name");
        bridge.Store.SummonOf(again.AgentId).Should().BeNull("the stored servitor is dropped, not restored, for an agent");
        again.Obs.Self.ServitorObjectId.Should().Be(0, "no servitor is out after the load");

        var summoned = await Cast(client, again.AgentId, SummonKatTheCat, 0, ticks: SummonCastMs);
        summoned.Obs.Single().Self.ServitorObjectId.Should().BeGreaterThan(0, "the mage can summon again, and the reagent is topped up");
    }

    [Fact]
    public async Task A_commanded_attack_sends_the_servitor_after_the_monster_the_mage_attacks()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });
        var mage = await client.CreateAgentAsync(Mage("Commander", instance.InstanceId));
        await Cast(client, mage.AgentId, SummonKatTheCat, 0, ticks: SummonCastMs);
        var monster = await client.SpawnNpcAsync(new SpawnNpcRequest { NpcId = RosterMonster, X = ArenaX + 60, Y = ArenaY, Z = ArenaZ, InstanceId = instance.InstanceId });

        var request = new StepRequest { TickMs = 100 };
        request.Actions.Add(new AgentAction { AgentId = mage.AgentId, Attack = new Attack { TargetObjectId = monster.ObjectId } });
        await client.StepAsync(request);

        var servitor = bridge.World.FindPlayer(mage.AgentId)!.Summon.Should().BeOfType<Servitor>().Subject;
        servitor.Ai.Intention.Should().Be(Intention.Attack, "the servitor is commanded to fight the mage's target");
        servitor.Ai.Target.Should().BeSameAs(bridge.World.FindObject(monster.ObjectId));
    }

    [Fact]
    public async Task The_mage_heals_its_servitor_with_servitor_heal_aimed_at_the_servitor()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });
        var mage = await client.CreateAgentAsync(Mage("Healer", instance.InstanceId));
        await Cast(client, mage.AgentId, SummonKatTheCat, 0, ticks: SummonCastMs);
        var servitor = bridge.World.FindPlayer(mage.AgentId)!.Summon.Should().BeOfType<Servitor>().Subject;
        servitor.CurrentHp = 500;

        await Cast(client, mage.AgentId, ServitorHeal, servitor.ObjectId, ticks: 5000);

        servitor.CurrentHp.Should().BeGreaterThan(500, "Servitor Heal restores the HP of the servitor it is aimed at");
    }

    /// <summary>
    /// The servitor's vitals and time are kept by the store when its owner leaves, and the character brings them back when it loads with the summon's skill.
    /// </summary>
    [Fact]
    public async Task A_saved_servitor_comes_back_with_its_vitals_and_time_when_its_character_is_loaded()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });
        var mage = await client.CreateAgentAsync(Mage("Restorer", instance.InstanceId));
        await Cast(client, mage.AgentId, SummonKatTheCat, 0, ticks: SummonCastMs);
        var servitor = bridge.World.FindPlayer(mage.AgentId)!.Summon.Should().BeOfType<Servitor>().Subject;
        servitor.CurrentHp = 500;

        await client.RemoveAgentAsync(new RemoveAgentRequest { AgentIds = { mage.AgentId } });
        var stored = bridge.Store.SummonOf(mage.AgentId);
        stored.Should().NotBeNull();
        stored!.CurHp.Should().Be(500, "the servitor is saved with the HP it has");
        stored.LifeTimeMs.Should().BeLessThan(servitor.LifeTimeMs, "the time it has left is saved");

        var record = bridge.Store.ListByAccount("rl_agents").Single(row => row.ObjectId == mage.AgentId);
        var player = bridge.Loader.Load(record);

        // A character restores a servitor only when it knows the summon skill at the level it was stored with, as the reference does; the agent learns its
        // class skills when it is created, and this check stands in for that.
        player.AddSkill(bridge.World.SkillTable.Find(SummonKatTheCat, 4)!);
        bridge.Loader.RestoreSummon(player);

        var restored = player.Summon.Should().BeOfType<Servitor>().Subject;
        restored.CurrentHp.Should().Be(500, "the servitor comes back with the HP it was saved with");
        restored.LifeTimeRemainingMs.Should().Be(stored.LifeTimeMs);
        restored.ReferenceSkillId.Should().Be(SummonKatTheCat);
    }

    /// <summary>Casts a skill at a target, then runs the world for the given time, and returns the response of the step.</summary>
    private static async Task<StepResponse> Cast(L2Env.V1.L2Env.L2EnvClient client, int agentId, int skillId, int targetObjectId, uint ticks)
    {
        var request = new StepRequest { TickMs = 100 };
        request.Actions.Add(new AgentAction
        {
            AgentId = agentId,
            UseSkill = new UseSkill { SkillId = skillId, TargetObjectId = targetObjectId },
        });
        await client.StepAsync(request);
        return await client.StepAsync(new StepRequest { TickMs = ticks });
    }

    private static CreateAgentRequest Mage(string name, int instanceId)
    {
        var request = new CreateAgentRequest
        {
            Name = name,
            ClassId = HumanWizard,
            X = ArenaX,
            Y = ArenaY,
            Z = ArenaZ,
            InstanceId = instanceId,
            Level = 39,
        };
        return request;
    }
}
