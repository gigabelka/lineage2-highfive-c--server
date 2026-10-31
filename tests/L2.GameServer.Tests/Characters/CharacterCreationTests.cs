using FluentAssertions;
using L2.Commons.Config;
using L2.Commons.Ids;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Sandbox;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace L2.GameServer.Tests.Characters;

public sealed class CharacterCreationTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 31, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_fighter_is_written_at_the_sandbox_point_with_its_derived_vitals_and_a_fresh_id()
    {
        var store = new RecordingCharacterStore();
        var ids = Ids();

        var refusal = Creation(store, ids: ids).Create("alice", Request("Hero"));

        refusal.Should().BeNull();
        var created = store.Created.Single();
        created.AccountName.Should().Be("alice");
        created.Name.Should().Be("Hero");
        created.ObjectId.Should().BeInRange(1000, 1009, "the first id the allocator hands out");
        created.Race.Should().Be(Race.Human);
        created.ClassId.Should().Be(0);
        created.Sex.Should().Be(0);
        created.Level.Should().Be(1);
        (created.MaxHp, created.MaxMp, created.MaxCp).Should().Be(
            (151, 73, 90),
            "100, 50 and 60 scaled by CON 33 (HP and CP) and MEN 30 (MP): 100 x 1.515625 is 151.5625, and so on");
        (created.X, created.Y, created.Z).Should().Be((82512, 148649, -3495));
        created.VitalityPoints.Should().Be(20_000);
        created.Title.Should().BeEmpty();
        created.CreateDate.Should().Be(new DateTime(2026, 10, 31));
        created.LastAccess.Should().Be(Now.ToUnixTimeMilliseconds());
        created.HairStyle.Should().Be(2);
        created.HairColor.Should().Be(1);
        created.Face.Should().Be(1);
    }

    [Fact]
    public void A_dark_fighter_scales_its_HP_with_its_own_constitution_and_its_MP_with_its_mentality()
    {
        var store = new RecordingCharacterStore();

        Creation(store).Create("alice", Request("Shadow", classId: 31, female: true, hairStyle: 6)).Should().BeNull();

        var created = store.Created.Single();
        created.Race.Should().Be(Race.DarkElf);
        created.Sex.Should().Be(1, "a female character is written with sex 1");
        created.HairStyle.Should().Be(6, "the seventh hair style is allowed for a female character");
        (created.MaxHp, created.MaxMp, created.MaxCp).Should().Be((150, 70, 90), "CON 32 gives 1.5 and MEN 26 gives 1.40625");
    }

    [Fact]
    public void The_starting_vitality_and_title_come_from_the_configuration()
    {
        var store = new RecordingCharacterStore();
        var config = DefaultConfig() with { StartingVitalityPoints = 0, StartingTitle = "Newbie" };

        Creation(store, config).Create("alice", Request("Hero")).Should().BeNull();

        store.Created.Single().VitalityPoints.Should().Be(0);
        store.Created.Single().Title.Should().Be("Newbie");
    }

    [Fact]
    public void The_refusal_for_a_full_account_applies_only_when_the_account_is_at_its_limit()
    {
        var full = Enumerable.Range(1, 7).Select(id => CharacterRecords.Create(id, $"Char{id}")).ToArray();

        Creation(new RecordingCharacterStore(full)).Create("alice", Request("Eighth")).Should().Be(CharacterCreationRefusal.TooManyCharacters);
        Creation(new RecordingCharacterStore(full), maxCharacters: 0).Create("alice", Request("Eighth")).Should().BeNull("0 means no limit");
        Creation(new RecordingCharacterStore(full)).Create("bob", Request("Eighth")).Should().BeNull("the limit is per account");
    }

    [Fact]
    public void A_taken_name_is_refused_whatever_its_case()
    {
        var store = new RecordingCharacterStore(CharacterRecords.Create(1, "Taken"));

        Creation(store).Create("alice", Request("TAKEN")).Should().Be(CharacterCreationRefusal.NameAlreadyExists);
        store.Created.Should().BeEmpty();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(999)]
    public void A_class_that_is_not_one_of_the_starting_classes_is_refused_as_a_failed_creation(int classId)
    {
        var store = new RecordingCharacterStore();

        Creation(store).Create("alice", Request("Hero", classId)).Should().Be(CharacterCreationRefusal.CreationFailed);
        store.Created.Should().BeEmpty();
    }

    [Fact]
    public void A_race_the_configuration_does_not_allow_is_refused_as_a_failed_creation()
    {
        var store = new RecordingCharacterStore();
        var config = DefaultConfig() with { AllowedRaces = new HashSet<Race> { Race.Human } };

        Creation(store, config).Create("alice", Request("Shadow", classId: 31)).Should().Be(CharacterCreationRefusal.CreationFailed);
        store.Created.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false, 5, 1, 1)]
    [InlineData(false, 2, 4, 1)]
    [InlineData(true, 7, 1, 1)]
    [InlineData(false, 2, 1, 3)]
    [InlineData(false, 2, 1, -1)]
    public void An_appearance_outside_the_creation_screen_is_refused_as_a_failed_creation(bool female, int hairStyle, int hairColor, int face)
    {
        var store = new RecordingCharacterStore();

        Creation(store).Create("alice", Request("Hero", female: female, hairStyle: hairStyle, hairColor: hairColor, face: face))
            .Should().Be(CharacterCreationRefusal.CreationFailed);
        store.Created.Should().BeEmpty();
    }

    [Fact]
    public void A_name_that_fails_the_name_rules_is_refused_before_the_store_is_read()
    {
        var store = new RecordingCharacterStore { FailReads = true };

        Creation(store).Create("alice", Request("Taken Too")).Should().Be(CharacterCreationRefusal.IncorrectName,
            "the reads would fail, so the name check must come first");
    }

    [Fact]
    public void A_failed_insert_is_refused_and_gives_its_id_back()
    {
        var store = new RecordingCharacterStore { FailInserts = true };
        var ids = Ids();
        var free = ids.FreeCount;

        Creation(store, ids: ids).Create("alice", Request("Hero")).Should().Be(CharacterCreationRefusal.CreationFailed);

        ids.FreeCount.Should().Be(free, "the id of the refused row is free again");
        store.Created.Should().BeEmpty();
    }

    [Fact]
    public void A_failed_read_is_refused_as_a_failed_creation_and_writes_nothing()
    {
        var store = new RecordingCharacterStore { FailReads = true };

        Creation(store).Create("alice", Request("Hero")).Should().Be(CharacterCreationRefusal.CreationFailed);
        store.Created.Should().BeEmpty();
    }

    [Fact]
    public void Without_an_id_allocator_the_creation_is_refused_as_a_failed_creation()
    {
        var store = new RecordingCharacterStore();
        var creation = new CharacterCreation(
            store,
            7,
            DefaultConfig(),
            TestDatapack.Shared,
            new SandboxConfig(new Location(82512, 148649, -3495)),
            new FakeTimeProvider(Now),
            () => null,
            NullLogger<CharacterCreation>.Instance);

        creation.Create("alice", Request("Hero")).Should().Be(CharacterCreationRefusal.CreationFailed);
        store.Created.Should().BeEmpty();
    }

    [Fact]
    public void An_invalid_name_template_falls_back_to_any_name_and_creation_still_works()
    {
        var store = new RecordingCharacterStore();
        var config = DefaultConfig() with { NameTemplate = "(" };

        Creation(store, config).Create("alice", Request("Hero")).Should().BeNull();
        store.Created.Should().ContainSingle();
    }

    [Fact]
    public void A_fighter_starts_with_its_class_equipment_worn_where_its_body_part_takes_it_and_the_rest_carried()
    {
        var store = new RecordingCharacterStore();

        Creation(store, ids: Ids()).Create("alice", Request("Hero")).Should().BeNull();

        var items = store.Created.Single().Items;
        items.Select(item => (item.ItemId, item.Count, item.Location, item.Slot)).Should().Equal(
            (2369, 1L, ItemLocation.Paperdoll, Paperdoll.RightHand),
            (10, 1L, ItemLocation.Inventory, 0),
            (1146, 1L, ItemLocation.Paperdoll, Paperdoll.Chest),
            (1147, 1L, ItemLocation.Paperdoll, Paperdoll.Legs),
            (5588, 1L, ItemLocation.Inventory, 1));
        items.Select(item => item.ObjectId).Should().OnlyHaveUniqueItems("every item takes its own object id");
        items.Should().OnlyContain(item => item.ObjectId >= 1000 && item.ObjectId <= 1010, "the ids come from the allocator");
    }

    private static CharacterCreation Creation(RecordingCharacterStore store, CharacterCreationConfig? config = null, int maxCharacters = 7, IdAllocator? ids = null) =>
        new(
            store,
            maxCharacters,
            config ?? DefaultConfig(),
            TestDatapack.Shared,
            new SandboxConfig(new Location(82512, 148649, -3495)),
            new FakeTimeProvider(Now),
            () => ids ?? Ids(),
            NullLogger<CharacterCreation>.Instance);

    /// <summary>The shipped values: the forbidden words, the five races of the reference's configuration, and 20000 vitality.</summary>
    private static CharacterCreationConfig DefaultConfig() => new(
        NameTemplate: ".*",
        ForbiddenNames: ["annou", "ammou", "amnou", "anmou", "anou", "amou"],
        AllowedRaces: new HashSet<Race> { Race.Human, Race.Elf, Race.DarkElf, Race.Orc, Race.Dwarf },
        StartingVitalityPoints: 20_000,
        StartingTitle: string.Empty);

    private static IdAllocator Ids() => new(new IdManagerConfig(false, 1000, 1010, 10, 0.8, 1.5), []);

    private static CharacterCreationRequest Request(
        string name,
        int classId = 0,
        bool female = false,
        int hairStyle = 2,
        int hairColor = 1,
        int face = 1) => new(name, female, classId, hairStyle, hairColor, face);
}
