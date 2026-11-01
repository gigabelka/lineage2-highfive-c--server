namespace L2.GameServer.Tests.Support;

/// <summary>The files of the repository that a test reads, found from the test's own output directory.</summary>
internal static class RepositoryPaths
{
    private static readonly Lazy<string> Root = new(Find);

    /// <summary>The directory that contains <c>L2.sln</c>.</summary>
    public static string RepositoryRoot => Root.Value;

    /// <summary>The merged configuration directory, which holds <c>AccessLevels.xml</c> and <c>AdminCommands.xml</c>.</summary>
    public static string ConfigDirectory => Path.Combine(RepositoryRoot, "config");

    /// <summary>The datapack root, which holds <c>data/</c>.</summary>
    public static string DatapackRoot => RepositoryRoot;

    private static string Find()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "L2.sln")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException($"L2.sln was not found above {AppContext.BaseDirectory}.");
    }
}
