using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Clients;

/// <summary>The world's random seed of the shipped <c>Development.ini</c>. A non-zero value is what the M11 parity comparisons use.</summary>
public sealed class DevelopmentSeedTests
{
    [Fact]
    public void The_shipped_file_leaves_the_generator_unseeded()
    {
        var development = IniConfigReader.Load(Path.Combine(RepositoryPaths.ConfigDirectory, "Development.ini"));

        development.GetInt("RandomSeed", 0).Should().Be(0);
    }

    [Fact]
    public void A_seed_can_be_set_in_the_file()
    {
        IniConfigReader.Parse("RandomSeed = 1234").GetInt("RandomSeed", 0).Should().Be(1234);
    }
}
