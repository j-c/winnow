using Winnow.Core.Abstractions;

namespace Winnow.Core.Taste;

/// <summary>What a suggestion was based on, seen from today (003 FR-021).</summary>
/// <param name="TasteChangedSince">Verdicts are now made with another description than this one was.</param>
/// <param name="Considered">The ratings that the model was given and that still exist, newest first.</param>
/// <param name="RemovedSince">How many more there were.</param>
public sealed record SuggestionBasis(bool TasteChangedSince, IReadOnlyList<RatedItem> Considered, int RemovedSince)
{
    /// <returns>Null for a suggestion from before spec 003: it was made together with its gist and by nobody's taste.</returns>
    public static async Task<SuggestionBasis?> OfAsync(Suggestion suggestion, ITasteRepository taste, TasteDescriptionService description, CancellationToken cancellationToken)
    {
        if (suggestion.TasteHash is null)
        {
            return null;
        }

        var considered = suggestion.RatingIds.Count == 0 ? [] : await taste.ListRatedAsync(suggestion.RatingIds, cancellationToken);
        return new SuggestionBasis(
            suggestion.TasteHash != (await description.GetAsync(cancellationToken)).Hash,
            [.. considered.OrderByDescending(r => r.Rating.RatedAt)],
            suggestion.RatingIds.Count - considered.Count);
    }
}
