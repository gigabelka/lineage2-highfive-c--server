using FluentAssertions;
using L2.Commons.Util;
using Xunit;

namespace L2.Commons.Tests.Util;

/// <remarks>
/// <see cref="Rnd.Seed"/> is process-wide state, so every test in this class joins one
/// non-parallel collection and resets the seed when it ends.
/// </remarks>
[Collection("Rnd")]
public sealed class RndTests : IDisposable
{
    public void Dispose() => Rnd.ResetSeed();

    [Fact]
    public void Get_bound_excludes_the_bound()
    {
        var samples = Enumerable.Range(0, 2000).Select(_ => Rnd.Get(3)).ToList();

        samples.Should().OnlyContain(value => value >= 0 && value < 3);
        samples.Should().Contain(0).And.Contain(2);
    }

    [Fact]
    public void Non_positive_bound_returns_zero()
    {
        Rnd.Get(0).Should().Be(0);
        Rnd.Get(-5).Should().Be(0);
    }

    [Fact]
    public void Get_origin_bound_includes_both_ends()
    {
        var samples = Enumerable.Range(0, 2000).Select(_ => Rnd.Get(3, 5)).ToList();

        samples.Should().OnlyContain(value => value >= 3 && value <= 5);
        samples.Should().Contain(3).And.Contain(5);
    }

    [Fact]
    public void Origin_not_below_bound_returns_origin()
    {
        Rnd.Get(5, 3).Should().Be(5);
    }

    [Fact]
    public void Seeded_generator_repeats_the_same_sequence()
    {
        Rnd.Seed(42);
        var first = Enumerable.Range(0, 20).Select(_ => Rnd.Get(1000)).ToList();

        Rnd.Seed(42);
        var second = Enumerable.Range(0, 20).Select(_ => Rnd.Get(1000)).ToList();

        second.Should().Equal(first);
    }

    [Fact]
    public void Gaussian_samples_have_mean_near_zero_and_unit_spread()
    {
        var samples = Enumerable.Range(0, 20_000).Select(_ => Rnd.NextGaussian()).ToList();

        samples.Average().Should().BeApproximately(0, 0.05);
        var variance = samples.Select(value => value * value).Average();
        variance.Should().BeApproximately(1, 0.05);
    }
}
