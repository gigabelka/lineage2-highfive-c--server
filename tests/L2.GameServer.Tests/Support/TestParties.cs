using L2.Commons.Config;
using L2.GameServer.Groups;

namespace L2.GameServer.Tests.Support;

/// <summary>The party settings of the tests: the reference's defaults for every key, so the party XP rate is 1 and not the shipped 0.</summary>
internal static class TestParties
{
    public static PartySettings Default { get; } = PartySettings.From(IniConfigReader.Parse(string.Empty), IniConfigReader.Parse(string.Empty));
}
