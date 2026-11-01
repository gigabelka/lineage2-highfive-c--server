using FluentAssertions;
using L2.GameServer.World;

namespace L2.GameServer.Tests.Support;

/// <summary>The assertions the target handler tests share. The order of a target list is the order of the world's regions, so the lists are compared as sets.</summary>
internal static class TargetAssertions
{
    /// <summary>The list holds exactly the expected objects, each once, in any order.</summary>
    public static void ShouldReachExactly(this IReadOnlyList<WorldObject> actual, params WorldObject[] expected)
    {
        actual.Should().HaveCount(expected.Length);
        foreach (var obj in expected)
        {
            actual.Should().Contain(obj);
        }
    }
}
