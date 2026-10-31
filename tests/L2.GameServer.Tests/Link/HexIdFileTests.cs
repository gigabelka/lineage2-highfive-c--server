using FluentAssertions;
using L2.Commons.Ids;
using L2.GameServer.Link;
using Xunit;

namespace L2.GameServer.Tests.Link;

public sealed class HexIdFileTests
{
    private static string TempPath() => Path.Combine(Path.GetTempPath(), $"hexid-{Guid.NewGuid():N}.txt");

    [Fact]
    public void A_created_hex_id_is_canonical_and_round_trips_through_its_bytes()
    {
        var text = HexIdFile.Create();

        HexId.Normalize(text).Should().Be(text, "the text is already in the canonical form");
        HexId.ToHex(HexId.FromHex(text)).Should().Be(text);
    }

    [Fact]
    public void The_file_gives_the_hex_id_and_the_assigned_id()
    {
        var path = TempPath();
        File.WriteAllText(path, "#comment\nHexID=-2ad66b3f483c22be097019f55c8abdf0\nServerID=2\n");
        try
        {
            var identity = HexIdFile.Load(path);

            identity.Should().Be(new HexIdentity("-2ad66b3f483c22be097019f55c8abdf0", 2));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_missing_file_gives_no_identity()
    {
        HexIdFile.Load(TempPath()).Should().BeNull();
    }

    [Fact]
    public void The_file_is_written_once_and_never_overwritten()
    {
        var path = TempPath();
        try
        {
            HexIdFile.SaveIfMissing(path, "-1f", 4);
            HexIdFile.SaveIfMissing(path, "-2e", 9);

            HexIdFile.Load(path).Should().Be(new HexIdentity("-1f", 4));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
