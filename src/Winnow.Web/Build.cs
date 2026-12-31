namespace Winnow.Web;

/// <summary>
/// Which Winnow this is, as the image says it (specs/002-ci-container-images/contracts/image.md). An image gets its version after it was
/// built and tested, so one from between two versions knows only its commit. Without an image both are null.
/// </summary>
public sealed record Build(string? Version, string? Commit)
{
    public const string VersionVariable = "WINNOW_VERSION";
    public const string CommitVariable = "WINNOW_COMMIT";

    public static Build From(IConfiguration configuration) => new(Text(configuration[VersionVariable]), Text(configuration[CommitVariable]));

    /// <summary>An image that was built without <c>scripts/build-image.sh</c> has an empty commit.</summary>
    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
