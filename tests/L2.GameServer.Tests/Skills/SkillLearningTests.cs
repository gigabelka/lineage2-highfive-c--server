using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Effects;
using L2.GameServer.Items;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Skills;

/// <summary>
/// The skills a character learns: the ones its store held come back with it, the ones its class tree gives it are taught when it loads, and only the
/// learned ones are written back, since an item, a set or a penalty gives temporary skills that the reference does not store.
/// </summary>
public sealed class SkillLearningTests
{
    private const int AutomaticSkill = 9000;
    private const int TrainerSkill = 9001;

    [Fact]
    public void Loading_a_character_restores_the_skills_the_store_holds()
    {
        var fixture = WorldFixture.Create(skillTable: Table((AutomaticSkill, 1), (TrainerSkill, 2)));
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Learner", account: "account");
        var store = new RecordingCharacterStore(record).WithSkills(record.ObjectId, new StoredSkill(TrainerSkill, 2));
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);

        var player = loader.Load(record);

        player.SkillLevel(TrainerSkill).Should().Be(2);
        player.LearnedSkills.Select(skill => (skill.Id, skill.Level)).Should().BeEquivalentTo([(AutomaticSkill, 1), (TrainerSkill, 2)]);
    }

    [Fact]
    public void Saving_a_character_writes_its_learned_skills_and_not_its_temporary_ones()
    {
        var fixture = WorldFixture.Create(skillTable: Table((AutomaticSkill, 1), (TrainerSkill, 1)));
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Keeper", account: "account");
        var store = new RecordingCharacterStore(record);
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);
        var player = new Player(fixture.Registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([]));
        player.LearnSkill(fixture.Registry.SkillTable.Find(AutomaticSkill, 1)!);
        player.AddSkill(fixture.Registry.SkillTable.Find(TrainerSkill, 1)!);

        loader.Save(player);

        store.SkillsOf(record.ObjectId).Should().Equal(new StoredSkill(AutomaticSkill, 1));
    }

    [Fact]
    public void Loading_teaches_the_automatic_skills_of_the_class_tree()
    {
        var fixture = WorldFixture.Create(skillTable: Table((AutomaticSkill, 1), (TrainerSkill, 1)));
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Newbie", account: "account");
        var loader = new CharacterLoader(new RecordingCharacterStore(record), TestDatapack.Shared, fixture.Registry);

        var player = loader.Load(record);

        player.SkillLevel(AutomaticSkill).Should().Be(1, "the tree gives it without a trainer");
        player.SkillLevel(TrainerSkill).Should().Be(0, "AutoLearnSkills is off in the shipped configuration");
    }

    [Fact]
    public void AutoLearnSkills_teaches_the_trainer_skills_too()
    {
        var fixture = WorldFixture.Create(skillTable: Table((AutomaticSkill, 1), (TrainerSkill, 1)));
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Gifted", account: "account");
        var loader = new CharacterLoader(
            new RecordingCharacterStore(record),
            TestDatapack.Shared,
            fixture.Registry,
            learn: new SkillLearnSettings(AutoLearnSkills: true));

        var player = loader.Load(record);

        player.LearnedSkills.Select(skill => skill.Id).Should().BeEquivalentTo([AutomaticSkill, TrainerSkill]);
    }

    [Fact]
    public void An_already_learned_skill_is_not_raised_to_a_level_the_character_has_not_reached()
    {
        var fixture = WorldFixture.Create(skillTable: Table((AutomaticSkill, 1), (AutomaticSkill, 10)));
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Low", account: "account");
        var store = new RecordingCharacterStore(record).WithSkills(record.ObjectId, new StoredSkill(AutomaticSkill, 1));
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);

        var player = loader.Load(record);

        player.SkillLevel(AutomaticSkill).Should().Be(1, "the tree's higher level opens at level ten");
    }

    private static SkillTable Table(params (int Id, int Level)[] levels)
    {
        var templates = levels.ToDictionary(
            key => key,
            key => SkillFixtures.Level(key.Id, key.Level, SkillFixtures.Values(("operateType", "P"))));
        return new SkillTable(
            (id, level) => templates.GetValueOrDefault((id, level)),
            TestSkills.Default,
            new DatapackEffectFactory());
    }
}
