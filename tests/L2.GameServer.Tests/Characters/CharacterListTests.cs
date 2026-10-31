using FluentAssertions;
using L2.GameServer.Characters;
using L2.GameServer.Tests.Support;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace L2.GameServer.Tests.Characters;

public sealed class CharacterListTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 31, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_character_whose_deletion_time_has_passed_is_removed_while_the_list_is_read()
    {
        var store = new RecordingCharacterStore(
            CharacterRecords.Create(1, "Expired", deleteTime: Now.AddMinutes(-1).ToUnixTimeMilliseconds()),
            CharacterRecords.Create(2, "Kept"));
        var list = new CharacterList(store, new FakeTimeProvider(Now), deleteAfterDays: 1);

        var characters = list.Load("alice");

        characters.Select(character => character.Name).Should().Equal("Kept");
        store.Deleted.Should().ContainSingle("the expired row is removed, as the reference removes it when it reads the list").Which.Should().Be(1);
    }

    [Fact]
    public void A_character_whose_deletion_is_pending_stays_in_the_list()
    {
        var store = new RecordingCharacterStore(
            CharacterRecords.Create(1, "Pending", deleteTime: Now.AddDays(1).ToUnixTimeMilliseconds()));
        var list = new CharacterList(store, new FakeTimeProvider(Now), deleteAfterDays: 1);

        var characters = list.Load("alice");

        characters.Should().ContainSingle();
        store.Deleted.Should().BeEmpty();
    }

    [Fact]
    public void A_delete_with_a_delay_sets_the_deletion_time_that_many_days_ahead()
    {
        var store = new RecordingCharacterStore(CharacterRecords.Create(1, "Doomed"));
        var list = new CharacterList(store, new FakeTimeProvider(Now), deleteAfterDays: 7);

        list.Delete(store.ListByAccount("alice")[0]);

        store.DeleteTimes[1].Should().Be(Now.AddDays(7).ToUnixTimeMilliseconds());
        store.Deleted.Should().BeEmpty("the row stays until its time passes");
    }

    [Fact]
    public void A_delete_with_no_delay_removes_the_character_at_once()
    {
        var store = new RecordingCharacterStore(CharacterRecords.Create(1, "Gone"));
        var list = new CharacterList(store, new FakeTimeProvider(Now), deleteAfterDays: 0);

        list.Delete(store.ListByAccount("alice")[0]);

        store.Deleted.Should().Equal(1);
        store.DeleteTimes.Should().BeEmpty();
    }
}
