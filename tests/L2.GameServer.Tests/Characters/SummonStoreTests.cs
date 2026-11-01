using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Characters;

/// <summary>
/// The servitor of a character in the store: a character that leaves the world keeps its live servitor's skill, vitals and time, a character with none or a
/// dead one keeps nothing, and a character that loads brings the servitor back only when it knows the summon skill it was stored under.
/// </summary>
public sealed class SummonStoreTests
{
    private const int KatTheCatNpcId = 14114;
    private const int SummonKatTheCat = 1111;
    private const int LifeTimeMs = 1_200_000;

    [Fact]
    public void Saving_a_character_with_a_live_servitor_stores_its_skill_its_vitals_and_its_time()
    {
        var fixture = WorldFixture.Create(npcs: Templates());
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Keeper", account: "account");
        var store = new RecordingCharacterStore(record);
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);
        var owner = new Player(fixture.Registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([]));
        var servitor = new Servitor(fixture.Registry, WorldFixture.NextObjectId(), Template(), owner, SummonKatTheCat, LifeTimeMs);
        servitor.Restore(hp: 500, mp: 100, lifeTimeRemainingMs: 600_000);
        owner.Summon = servitor;

        loader.Save(owner);

        store.Summons.Should().ContainKey(record.ObjectId).WhoseValue.Should().Be(new StoredSummon(SummonKatTheCat, 500, 100, 600_000));
    }

    [Fact]
    public void Saving_a_character_with_no_servitor_or_a_dead_one_forgets_the_stored_one()
    {
        var fixture = WorldFixture.Create(npcs: Templates());
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Forgetter", account: "account");
        var store = new RecordingCharacterStore(record);
        store.Summons[record.ObjectId] = new StoredSummon(SummonKatTheCat, 1, 1, 1);
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);
        var owner = new Player(fixture.Registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([]));

        loader.Save(owner);
        store.Summons.Should().NotContainKey(record.ObjectId, "no servitor is out");

        store.Summons[record.ObjectId] = new StoredSummon(SummonKatTheCat, 1, 1, 1);
        owner.Summon = new Servitor(fixture.Registry, WorldFixture.NextObjectId(), Template(), owner, SummonKatTheCat, LifeTimeMs);
        owner.Summon.Die();
        loader.Save(owner);
        store.Summons.Should().NotContainKey(record.ObjectId, "a dead servitor is not kept");
    }

    [Fact]
    public void Restoring_a_character_with_no_stored_servitor_does_nothing()
    {
        var fixture = WorldFixture.Create(npcs: Templates());
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Nobody", account: "account");
        var loader = new CharacterLoader(new RecordingCharacterStore(record), TestDatapack.Shared, fixture.Registry);
        var owner = new Player(fixture.Registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([]));

        loader.RestoreSummon(owner);

        owner.Summon.Should().BeNull();
    }

    [Fact]
    public void A_stored_servitor_whose_skill_the_character_does_not_know_is_forgotten_and_not_restored()
    {
        var fixture = WorldFixture.Create(npcs: Templates());
        var record = CharacterRecords.Create(WorldFixture.NextObjectId(), "Unlearned", account: "account");
        var store = new RecordingCharacterStore(record);
        store.Summons[record.ObjectId] = new StoredSummon(SummonKatTheCat, 500, 100, 600_000);
        var loader = new CharacterLoader(store, TestDatapack.Shared, fixture.Registry);
        var owner = new Player(fixture.Registry, record, PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([]));

        loader.RestoreSummon(owner);

        owner.Summon.Should().BeNull("the character cannot summon with a skill it does not know");
        store.Summons.Should().NotContainKey(record.ObjectId);
    }

    /// <summary>The NPC templates of a datapack with Kat the Cat, a pet-type template, written to a temporary directory.</summary>
    private static NpcTemplates Templates()
    {
        var directory = Directory.CreateTempSubdirectory("l2-store-npcs-").FullName;
        var list = new System.Xml.Linq.XElement("list", NpcFixtures.Template(KatTheCatNpcId, level: 37, type: "Pet").Source);
        File.WriteAllText(Path.Combine(directory, "npcs.xml"), new System.Xml.Linq.XDocument(list).ToString());
        return NpcTemplates.Load(directory, customNpcs: false);
    }

    private static NpcTemplate Template() => NpcFixtures.Template(KatTheCatNpcId, level: 37, type: "Pet");
}
