using Winnow.Core.Items;

namespace Winnow.Core.Gists;

/// <summary>What a gist's creator proposes before it is validated and numbered.</summary>
public sealed record KeyPointDraft(string Text, int StartSeconds, string? Quote, bool WorthJumpingTo);

public sealed class KeyPoint
{
    private KeyPoint()
    {
    }

    public string GistItemId { get; private set; } = string.Empty;

    public int Ordinal { get; private set; }

    public string Text { get; private set; } = string.Empty;

    public int StartSeconds { get; private set; }

    /// <summary>Verbatim text from the captions, in the caption language (FR-014).</summary>
    public string? Quote { get; private set; }

    public bool WorthJumpingTo { get; private set; }

    /// <summary>The id of the transcript element where this point's segment starts.</summary>
    public string TranscriptAnchor => $"t{StartSeconds}";

    public string VideoUrl(YouTubeVideoId video) => video.WatchUrl(StartSeconds);

    internal static KeyPoint From(string gistItemId, int ordinal, KeyPointDraft draft) => new()
    {
        GistItemId = gistItemId,
        Ordinal = ordinal,
        Text = draft.Text.Trim(),
        StartSeconds = draft.StartSeconds,
        Quote = string.IsNullOrWhiteSpace(draft.Quote) ? null : draft.Quote.Trim(),
        WorthJumpingTo = draft.WorthJumpingTo,
    };
}
