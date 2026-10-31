namespace L2.LoginServer.Tests.Support;

/// <summary>Finds files of the repository, such as the shipped <c>data/servername.xml</c>, from the test's output folder.</summary>
internal static class RepositoryFiles
{
    /// <summary>The repository root: the first folder above the test output that holds <c>L2.sln</c>.</summary>
    public static string Root
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "L2.sln")))
            {
                directory = directory.Parent;
            }

            return directory?.FullName ?? throw new InvalidOperationException("The repository root (L2.sln) was not found above the test output.");
        }
    }

    /// <summary>A path below the repository root, such as <c>Of("data", "servername.xml")</c>.</summary>
    public static string Of(params string[] parts) => Path.Combine([Root, .. parts]);
}
