namespace Winnow.TestSupport;

/// <summary>Locates the repository root and the shared fixture directories.</summary>
public static class RepoPaths
{
    private static readonly Lazy<string> RootPath = new(FindRoot);

    public static string Root => RootPath.Value;

    public static string Fixtures => Path.Combine(Root, "tests", "Fixtures");

    public static string YouTubeFixtures => Path.Combine(Fixtures, "youtube");

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Winnow.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Could not find Winnow.sln above " + AppContext.BaseDirectory);
    }
}
