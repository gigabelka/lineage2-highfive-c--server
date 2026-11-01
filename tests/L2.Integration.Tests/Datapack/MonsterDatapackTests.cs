using FluentAssertions;
using L2.GameServer.Data;
using L2.Integration.Tests.Support;
using Xunit;

namespace L2.Integration.Tests.Datapack;

/// <summary>
/// The monster templates of the trimmed datapack (PLAN.md, M7): every template the sandbox can spawn reads its AI attributes and its drop list without
/// an error, and the trainer's roster is spawnable. The tests are skipped when <c>data/</c> is absent.
/// </summary>
public sealed class MonsterDatapackTests
{
    /// <summary>The NPC ids the trainer's profiles and its mob roster use (PLAN.md, the trainer coordinates and roster).</summary>
    private static readonly int[] TrainerRoster = [20583, 20584, 20585, 20586, 20587, 22029, 22030];

    private static readonly string[] SpawnableTypes = ["Monster", "RaidBoss", "GrandBoss", "Guard"];

    [SkippableFact]
    public void Every_spawnable_template_reads_its_ai_attributes_and_its_drop_list()
    {
        var data = Path.Combine(RepositoryRoot.Value, "data");
        Skip.IfNot(Directory.Exists(data), "The trimmed datapack is not in the working tree (data/ is missing).");
        var npcs = new DatapackRegistries(data).Npcs;

        var spawnable = npcs.All.Where(template => SpawnableTypes.Contains(template.Type)).ToList();

        spawnable.Should().NotBeEmpty();
        foreach (var template in spawnable)
        {
            var act = () =>
            {
                _ = NpcAi.From(template);
                _ = NpcDropTable.From(template).Roll();
            };
            act.Should().NotThrow($"template {template.Id} ({template.Type}) must read its AI and its drops");
        }
    }

    [SkippableFact]
    public void The_trainer_roster_is_spawnable_as_a_monster_class()
    {
        var data = Path.Combine(RepositoryRoot.Value, "data");
        Skip.IfNot(Directory.Exists(data), "The trimmed datapack is not in the working tree (data/ is missing).");
        var npcs = new DatapackRegistries(data).Npcs;

        foreach (var id in TrainerRoster)
        {
            var template = npcs.Find(id);
            template.Should().NotBeNull($"the trainer's roster id {id} is in the datapack");
            SpawnableTypes.Should().Contain(template!.Type, $"template {id} must be a monster, a boss or a guard to be spawned");
        }
    }
}
