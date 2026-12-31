using Winnow.Core.Gists;
using Winnow.Core.Search;

namespace Winnow.Core.Taste;

/// <summary>The names that the API and the export file use.</summary>
public static class WireNames
{
    public static string ToWireName(this Verdict verdict) => verdict switch
    {
        Verdict.Watch => "watch",
        Verdict.Skim => "skim",
        _ => "skip",
    };

    /// <summary>Null for any other text, also in another case.</summary>
    public static Verdict? VerdictOf(string? wireName) =>
        Enum.GetValues<Verdict>().Where(v => v.ToWireName() == wireName).Select(v => (Verdict?)v).FirstOrDefault();

    public static string ToWireName(this RatingReason reason) => reason switch
    {
        RatingReason.GistWasEnough => "gist_was_enough",
        RatingReason.NeededTheDetail => "needed_the_detail",
        RatingReason.NotMyInterest => "not_my_interest",
        _ => "entertainment_only",
    };

    /// <summary>Of the texts that a found item can be explained by. Its title and channel are in the row anyway.</summary>
    public static string ToWireName(this TextPlace place) => place switch
    {
        TextPlace.Tag => "tag",
        TextPlace.Summary => "summary",
        TextPlace.KeyPoint => "keyPoint",
        TextPlace.Quote => "quote",
        _ => "watching",
    };

    public static string ToWireName(this AdditionKind kind) => kind == AdditionKind.Substance ? "substance" : "filler";
}
