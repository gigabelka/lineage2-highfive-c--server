using FluentAssertions;
using L2.Commons.Config;
using L2.Commons.Ids;
using L2.Commons.Tests.Support;
using Xunit;

namespace L2.Commons.Tests.Ids;

public sealed class IdAllocatorTests
{
    private static IdManagerConfig Range(int first, int last, int initialCapacity = 64, double threshold = 0.9) =>
        new(DatabaseCleanUp: true, FirstObjectId: first, LastObjectId: last,
            InitialCapacity: initialCapacity, ResizeThreshold: threshold, ResizeMultiplier: 1.1);

    [Fact]
    public void Hands_out_consecutive_ids_from_the_first_id()
    {
        var allocator = new IdAllocator(Range(100, 110), []);

        Enumerable.Range(0, 5).Select(_ => allocator.GetNextId()).Should().Equal(100, 101, 102, 103, 104);
    }

    [Fact]
    public void Exhaustion_throws_and_is_recoverable_after_a_release()
    {
        var allocator = new IdAllocator(Range(10, 12), []);
        allocator.GetNextId();
        allocator.GetNextId();

        var act = () => allocator.GetNextId();
        act.Should().Throw<InvalidOperationException>();

        allocator.ReleaseId(11);
        allocator.GetNextId().Should().Be(11);
    }

    [Fact]
    public void Skips_ids_that_are_already_used_in_the_database()
    {
        var allocator = new IdAllocator(Range(100, 110), [101, 103]);

        Enumerable.Range(0, 4).Select(_ => allocator.GetNextId()).Should().Equal(100, 102, 104, 105);
    }

    [Fact]
    public void Used_ids_outside_the_range_are_ignored_with_a_warning()
    {
        var logger = new CapturingLogger<IdAllocator>();

        var allocator = new IdAllocator(Range(100, 110), [5, 200, 100], logger);

        allocator.GetNextId().Should().Be(101);
        logger.Warnings.Should().HaveCount(2);
    }

    [Fact]
    public void Release_does_not_move_the_cursor_back()
    {
        var allocator = new IdAllocator(Range(10, 14), []);
        allocator.GetNextId(); // 10
        allocator.GetNextId(); // 11
        allocator.GetNextId(); // 12

        allocator.ReleaseId(10);

        allocator.GetNextId().Should().Be(13, "the released 10 waits for the cursor to wrap");
        allocator.GetNextId().Should().Be(10, "after the wrap the released id is reused");
    }

    [Fact]
    public void Releasing_an_id_that_is_not_in_use_is_logged_and_ignored()
    {
        var logger = new CapturingLogger<IdAllocator>();
        var allocator = new IdAllocator(Range(100, 110), [], logger);

        allocator.ReleaseId(105);

        logger.Warnings.Should().ContainSingle();
        allocator.FreeCount.Should().Be(10);
    }

    [Fact]
    public void Free_count_tracks_allocations_and_releases()
    {
        var allocator = new IdAllocator(Range(0, 10), [3]);

        var first = allocator.GetNextId();
        allocator.FreeCount.Should().Be(8);

        allocator.ReleaseId(first);
        allocator.FreeCount.Should().Be(9);
    }

    [Fact]
    public void Bitmap_grows_on_demand_without_repeating_or_skipping_ids()
    {
        var allocator = new IdAllocator(Range(1000, 1000 + 5000, initialCapacity: 64, threshold: 0.5), []);

        var ids = Enumerable.Range(0, 3000).Select(_ => allocator.GetNextId()).ToList();

        ids.Should().Equal(Enumerable.Range(1000, 3000));
        allocator.Capacity.Should().BeGreaterThan(64);
    }

    [Fact]
    public void Ids_are_unique_under_concurrent_allocation()
    {
        var allocator = new IdAllocator(Range(0, 100_000, initialCapacity: 256), []);

        var ids = Enumerable.Range(0, 8)
            .AsParallel()
            .SelectMany(_ => Enumerable.Range(0, 500).Select(_ => allocator.GetNextId()))
            .ToList();

        ids.Should().HaveCount(4000);
        ids.Distinct().Should().HaveCount(4000);
        allocator.FreeCount.Should().Be(100_000 - 4000);
    }

    [Fact]
    public void Config_with_an_empty_range_is_rejected()
    {
        var act = () => new IdAllocator(Range(10, 10), []);

        act.Should().Throw<InvalidOperationException>();
    }

    [Theory]
    [InlineData(0.0, 1.1)]
    [InlineData(1.5, 1.1)]
    [InlineData(0.9, 1.0)]
    public void Config_with_out_of_range_growth_settings_is_rejected(double threshold, double multiplier)
    {
        var config = new IdManagerConfig(true, 0, 100, 64, threshold, multiplier);

        var act = () => config.Validate();

        act.Should().Throw<InvalidOperationException>();
    }
}
