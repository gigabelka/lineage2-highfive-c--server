namespace L2.Integration.Tests.Support;

/// <summary>Locates the schema that ships in the repository's <c>sql/</c> directory.</summary>
internal static class ShippedSchema
{
    private static readonly Lazy<string> Root = new(FindRoot);

    public static string Directory => System.IO.Path.Combine(Root.Value, "sql");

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
