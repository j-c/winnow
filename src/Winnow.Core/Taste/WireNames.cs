using Winnow.Core.Gists;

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

    public static string ToWireName(this RatingReason reason) => reason switch
    {
        RatingReason.GistWasEnough => "gist_was_enough",
        RatingReason.NeededTheDetail => "needed_the_detail",
        RatingReason.NotMyInterest => "not_my_interest",
        _ => "entertainment_only",
    };

    public static string ToWireName(this AdditionKind kind) => kind == AdditionKind.Substance ? "substance" : "filler";
}
