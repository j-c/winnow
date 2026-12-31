using Winnow.Core.Abstractions;
using Winnow.Core.Gists;

namespace Winnow.Core.Search;

/// <summary>Where a text of an item stands.</summary>
public enum TextPlace
{
    Title,
    Channel,
    Tag,
    Summary,
    KeyPoint,
    Quote,
    Watching,
}

/// <summary>A text that is searched.</summary>
public sealed record SearchedText(TextPlace Place, string Text)
{
    /// <summary>
    /// The texts of an item that are searched, in the order of the gist (matching.md, 5). Filler is left out: it says what is not worth
    /// watching. A gist that is still being made is not there yet for the owner, so it is not searched either.
    /// </summary>
    public static IEnumerable<SearchedText> Of(ItemTexts item, bool isDone)
    {
        IEnumerable<(TextPlace Place, string? Text)> texts = [(TextPlace.Title, item.Title), (TextPlace.Channel, item.ChannelName)];
        if (isDone && item.Gist is { } gist)
        {
            texts =
            [
                .. texts,
                .. gist.Tags.Select(t => (TextPlace.Tag, (string?)t.Name)),
                (TextPlace.Summary, gist.Tldr),
                .. gist.KeyPoints.SelectMany(k => new[] { (TextPlace.KeyPoint, (string?)k.Text), (TextPlace.Quote, k.Quote) }),
                .. (gist.Additions ?? []).Where(a => a.Kind != AdditionKind.Filler).Select(a => (TextPlace.Watching, (string?)a.What)),
            ];
        }

        return texts.Where(t => !string.IsNullOrWhiteSpace(t.Text)).Select(t => new SearchedText(t.Place, t.Text!));
    }
}
