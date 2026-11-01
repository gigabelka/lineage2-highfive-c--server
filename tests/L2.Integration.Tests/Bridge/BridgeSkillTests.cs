using FluentAssertions;
using L2Env.V1;
using Xunit;

namespace L2.Integration.Tests.Bridge;

/// <summary>
/// A skill action is carried out for an agent that knows the skill and has its target in reach: the skill goes into its reuse delay, which the observations
/// report. The episode test does not check the skills, because its agents die to the roster within seconds, which is the datapack's balance for a character
/// with no armour, so it could not tell a refused skill from a dead agent.
/// </summary>
public sealed class BridgeSkillTests
{
    private const int ArenaX = 72300;
    private const int ArenaY = 81100;
    private const int ArenaZ = -3474;

    [Fact]
    public async Task A_skill_action_on_a_target_in_reach_puts_the_skill_into_its_reuse_delay()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ, Pvp = false });
        var caster = await client.CreateAgentAsync(new CreateAgentRequest
        {
            Name = "Caster",
            ClassId = 10,
            X = ArenaX,
            Y = ArenaY,
            Z = ArenaZ,
            InstanceId = instance.InstanceId,
            Level = 40,
        });
        var monster = await client.SpawnNpcAsync(new SpawnNpcRequest
        {
            NpcId = 20583,
            X = ArenaX + 40,
            Y = ArenaY,
            Z = ArenaZ,
            InstanceId = instance.InstanceId,
        });
        monster.ObjectId.Should().BeGreaterThan(0);

        var skills = caster.Obs.Skills.Where(skill => !skill.Disabled).Select(skill => skill.SkillId).ToList();
        skills.Should().NotBeEmpty("the class skills that are learned at creation are known to the agent");

        var reused = false;
        foreach (var skillId in skills)
        {
            var request = new StepRequest { TickMs = 100 };
            request.Actions.Add(new AgentAction
            {
                AgentId = caster.AgentId,
                UseSkill = new UseSkill { SkillId = skillId, TargetObjectId = monster.ObjectId },
            });
            var step = await client.StepAsync(request);
            for (var tick = 0; tick < 5 && !reused; tick++)
            {
                step = await client.StepAsync(new StepRequest { TickMs = 100 });
                reused = step.Obs.Single().Skills.Any(skill => skill.SkillId == skillId && skill.RemainingReuseMs > 0);
            }

            if (reused)
            {
                break;
            }
        }

        reused.Should().BeTrue("one of the agent's skills was cast on the monster in reach, and it is in its reuse delay now");
    }
}
