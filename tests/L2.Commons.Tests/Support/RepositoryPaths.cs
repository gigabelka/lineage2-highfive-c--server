namespace L2.Commons.Tests.Support;

/// <summary>Locates files of the repository from the test binary's directory.</summary>
internal static class RepositoryPaths
{
    private static readonly Lazy<string> Root = new(FindRoot);

    /// <summary>The directory that contains <c>L2.sln</c>.</summary>
    public static string RepositoryRoot => Root.Value;

    /// <summary>The merged <c>config/</c> tree.</summary>
    public static string ConfigDirectory => Path.Combine(RepositoryRoot, "config");

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "L2.sln")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("L2.sln was not found above " + AppContext.BaseDirectory);
    }
}
