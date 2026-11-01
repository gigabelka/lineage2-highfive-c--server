using FluentAssertions;
using L2Env.V1;
using Xunit;

namespace L2.Integration.Tests.Bridge;

/// <summary>
/// The M8 exit criterion, run through the wire: an instance at the trainer's default coordinates, four agents in it, a party, the monster roster, a few hundred
/// steps with move, attack and skill actions, a reset that leaves the monsters alone, a fight after the reset, and the destruction of the instance. The
/// checks are the criterion's: the agents attack after the first reset, the counts agree, and the world does not grow from one episode to the next.
/// </summary>
public sealed class BridgeEpisodeTests
{
    /// <summary>The default coordinates of the trainer's arena, Timak Outpost (<c>ref:rl/python/human/smoke_test.py</c>).</summary>
    private const int ArenaX = 72300;
    private const int ArenaY = 81100;
    private const int ArenaZ = -3474;

    /// <summary>The roster the trainer's monsters come from (<c>ref:rl/python/human/party_profile.py</c>).</summary>
    private static readonly int[] Roster = [20583, 20584, 20585, 20586, 20587, 22029, 22030];

    /// <summary>One class per role of the trainer's party: a fighter, a mystic, an elven mystic and a dark fighter.</summary>
    private static readonly int[] AgentClasses = [0, 10, 18, 31];

    private const int StepTickMs = 100;

    [Fact]
    public async Task An_episode_fights_the_roster_resets_the_agents_and_leaves_no_world_behind()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;

        var ping = await client.PingAsync(new PingRequest { ClientTimeMs = 0 });
        ping.Version.Should().Be("1.0");
        var baseline = (await client.StatsAsync(new StatsRequest())).WorldObjects;

        // Episode one: the agents are created, grouped, and given the roster.
        var first = await StartEpisodeAsync(client, "Alpha");
        first.Party.Should().Be(AgentClasses.Length, "the four agents form one party");
        first.Monsters.Should().HaveCount(Roster.Length, "every monster of the roster is spawned");
        first.Skills.Should().Contain(skills => skills > 0, "the class skills are learned at creation");

        var firstEvents = new List<Event>();
        var fight = await FightAsync(client, first, steps: 150, firstEvents);

        firstEvents.Should().Contain(evt => evt.Kind == EventKind.DamageReceived && first.Agents.Contains(evt.AttackerObjectId),
            "an agent's attack lands, and the damage comes over the wire");
        fight.Moved.Should().BeTrue("the agents walk towards the monsters they fight");

        var equip = await client.StepAsync(new StepRequest
        {
            TickMs = StepTickMs,
            Actions = { new AgentAction { AgentId = first.Agents[0], EquipItem = new EquipItem { ItemId = 57 } } },
        });
        equip.Obs.Single(obs => obs.AgentId == first.Agents[0]).ActionsFailed.Should().BeGreaterThan(0, "an equip action is refused and counted, not thrown");

        var stats = await client.StatsAsync(new StatsRequest());
        stats.Agents.Should().Be(AgentClasses.Length, "the agents are registered");
        stats.TrackedNpcs.Should().BeInRange(0, Roster.Length, "a monster that left the world is no longer tracked");

        // The reset keeps the monsters, puts the agents back to full health at home, and clears their counters.
        var trackedBeforeReset = stats.TrackedNpcs;
        var reset = await client.ResetAsync(new ResetRequest());
        reset.Obs.Should().HaveCount(AgentClasses.Length, "an empty list resets every agent");
        foreach (var obs in reset.Obs)
        {
            obs.Self.Dead.Should().BeFalse("a reset revives an agent");
            obs.Self.Hp.Should().Be(obs.Self.MaxHp, "a reset restores the vitals");
            obs.ActionsFailed.Should().Be(0, "a reset clears the counters");
        }

        (await client.StatsAsync(new StatsRequest())).TrackedNpcs.Should().Be(trackedBeforeReset, "a reset does not touch the monsters");

        // The agents still fight after the reset, against monsters spawned for it.
        var fresh = await SpawnAsync(client, first.InstanceId, first.Agents, roster: [Roster[0], Roster[1]]);
        var afterResetEvents = new List<Event>();
        await FightAsync(client, first with { Monsters = [.. first.Monsters, .. fresh] }, steps: 60, afterResetEvents);
        afterResetEvents.Should().Contain(evt => evt.Kind == EventKind.DamageReceived && first.Agents.Contains(evt.AttackerObjectId),
            "the agents attack again after the first reset");

        // The episode ends: the monsters are despawned, the instance is destroyed, and the agents are at home in the shared world.
        var despawnRequest = new DespawnNpcRequest();
        despawnRequest.ObjectIds.AddRange(first.Monsters.Concat(fresh));
        var despawned = await client.DespawnNpcAsync(despawnRequest);
        despawned.Removed.Should().BeLessThanOrEqualTo(Roster.Length + fresh.Count);
        (await client.DestroyInstanceAsync(new DestroyInstanceRequest { InstanceId = first.InstanceId })).Destroyed.Should().Be(1);
        var endOfFirst = await client.StatsAsync(new StatsRequest());
        endOfFirst.TrackedNpcs.Should().Be(0, "no monster of the bridge is left");
        endOfFirst.Agents.Should().Be(AgentClasses.Length, "the agents survive their episode");
        endOfFirst.WorldObjects.Should().Be(baseline + AgentClasses.Length, "only the agents are left in the world");

        // Episode two: the same agents, moved into a new instance, fight the roster again, and the world does not grow.
        var removed = await client.RemoveAgentAsync(new RemoveAgentRequest());
        removed.Removed.Should().Be(AgentClasses.Length, "an empty list removes every agent");
        (await client.StatsAsync(new StatsRequest())).WorldObjects.Should().Be(baseline);

        var second = await StartEpisodeAsync(client, "Alpha");
        var secondEvents = new List<Event>();
        await FightAsync(client, second, steps: 80, secondEvents);
        secondEvents.Should().Contain(evt => evt.Kind == EventKind.DamageReceived && second.Agents.Contains(evt.AttackerObjectId),
            "the second episode fights too");

        var secondDespawn = new DespawnNpcRequest();
        secondDespawn.ObjectIds.AddRange(second.Monsters);
        await client.DespawnNpcAsync(secondDespawn);
        (await client.DestroyInstanceAsync(new DestroyInstanceRequest { InstanceId = second.InstanceId })).Destroyed.Should().Be(1);
        var endOfSecond = await client.StatsAsync(new StatsRequest());
        endOfSecond.WorldObjects.Should().Be(endOfFirst.WorldObjects, "the second episode leaves the world as the first one did");
        endOfSecond.TrackedNpcs.Should().Be(0);
    }

    /// <summary>What a fight showed: whether an agent walked, and whether a skill was cast.</summary>
    private sealed record FightResult(bool Moved);

    /// <summary>The ids of one episode's instance, agents and monsters, and the party it formed.</summary>
    private sealed record Episode(int InstanceId, IReadOnlyList<int> Agents, IReadOnlyList<int> Monsters, int Party, IReadOnlyList<int> Skills);

    /// <summary>
    /// Creates the instance, its four agents, their party and the roster. The agents are placed in a row, each in its own spot of the arena, and each monster
    /// is given an agent to hate from the start.
    /// </summary>
    private static async Task<Episode> StartEpisodeAsync(L2Env.V1.L2Env.L2EnvClient client, string prefix)
    {
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ, Pvp = false });
        var agents = new List<int>();
        var skills = new List<int>();
        for (var index = 0; index < AgentClasses.Length; index++)
        {
            var created = await client.CreateAgentAsync(new CreateAgentRequest
            {
                Name = $"{prefix}{index}",
                ClassId = AgentClasses[index],
                X = ArenaX + (60 * index),
                Y = ArenaY,
                Z = ArenaZ,
                InstanceId = instance.InstanceId,
                Level = 40,
            });
            agents.Add(created.AgentId);
            skills.Add(created.Obs.Skills.Count);
        }

        var request = new FormPartyRequest();
        request.AgentIds.AddRange(agents);
        var party = await client.FormPartyAsync(request);

        var monsters = await SpawnAsync(client, instance.InstanceId, agents, Roster);
        return new Episode(instance.InstanceId, agents, monsters, party.Size, skills);
    }

    /// <summary>Spawns each monster of the roster at its own spot, with an agent for it to hate from the start.</summary>
    private static async Task<IReadOnlyList<int>> SpawnAsync(L2Env.V1.L2Env.L2EnvClient client, int instanceId, IReadOnlyList<int> agents, int[] roster)
    {
        var monsters = new List<int>();
        for (var index = 0; index < roster.Length; index++)
        {
            var spawned = await client.SpawnNpcAsync(new SpawnNpcRequest
            {
                NpcId = roster[index],
                X = ArenaX + 200 + (40 * index),
                Y = ArenaY,
                Z = ArenaZ,
                Heading = 0,
                InstanceId = instanceId,
                AggroObjectId = agents[index % agents.Count],
            });
            spawned.ObjectId.Should().BeGreaterThan(0, $"monster {roster[index]} is spawned");
            monsters.Add(spawned.ObjectId);
        }

        return monsters;
    }

    /// <summary>
    /// Runs the steps of a fight: each agent attacks its monster on every step, one agent walks a little each tenth step, and each agent casts the first skill
    /// it reports as ready every tenth step, while it lives. The events of the steps are collected into <paramref name="events"/>.
    /// </summary>
    /// <returns>Whether an agent moved from its starting point.</returns>
    private static async Task<FightResult> FightAsync(L2Env.V1.L2Env.L2EnvClient client, Episode episode, int steps, List<Event> events)
    {
        var start = await client.StepAsync(new StepRequest { TickMs = StepTickMs });
        var origin = start.Obs.ToDictionary(obs => obs.AgentId, obs => (obs.Self.X, obs.Self.Y));
        var latest = start;
        for (var step = 0; step < steps; step++)
        {
            var request = new StepRequest { TickMs = StepTickMs };
            for (var index = 0; index < episode.Agents.Count; index++)
            {
                var agent = episode.Agents[index];
                var monster = episode.Monsters[index % episode.Monsters.Count];
                request.Actions.Add(new AgentAction { AgentId = agent, Attack = new Attack { TargetObjectId = monster } });
                if (step % 10 == 0 && index == 0)
                {
                    request.Actions.Add(new AgentAction { AgentId = agent, MoveRelative = new MoveRelative { Dx = 20, Dy = 0 } });
                }

                var ready = latest.Obs.Single(obs => obs.AgentId == agent).Skills.FirstOrDefault(skill => !skill.Disabled && skill.RemainingReuseMs == 0);
                if (step % 10 == 0 && ready is not null)
                {
                    request.Actions.Add(new AgentAction { AgentId = agent, UseSkill = new UseSkill { SkillId = ready.SkillId, TargetObjectId = monster } });
                }
            }

            latest = await client.StepAsync(request);
            events.AddRange(latest.Events);
        }

        var moved = latest.Obs.Any(obs => origin.TryGetValue(obs.AgentId, out var from) && (obs.Self.X != from.X || obs.Self.Y != from.Y));

        return new FightResult(moved);
    }
}
