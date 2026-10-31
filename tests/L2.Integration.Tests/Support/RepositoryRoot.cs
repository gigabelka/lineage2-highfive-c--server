namespace L2.Integration.Tests.Support;

/// <summary>Locates the repository root, the directory that holds <c>L2.sln</c>, so tests can read the trimmed datapack in <c>data/</c>.</summary>
internal static class RepositoryRoot
{
    private static readonly Lazy<string> Root = new(FindRoot);

    public static string Value => Root.Value;

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(System.IO.Path.Combine(directory.FullName, "L2.sln")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("L2.sln was not found above " + AppContext.BaseDirectory);
    }
}
