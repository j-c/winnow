namespace Winnow.Core.Items;

/// <summary>
/// What a phone hands over when something is shared to Winnow (008, data-model.md "Shared text"). Which field holds the link, and what else
/// stands around it, is up to the app that shares.
/// </summary>
public sealed record SharedText(string? Title, string? Text, string? Url)
{
    private const int MaxShownLength = 500;

    /// <summary>What may stand around a link in a sentence. None of it can be the end of a video's link.</summary>
    private const string Punctuation = "()[]{}<>\"'“”‘’«»„.,;:!?…";

    private static readonly char[]? AnyWhiteSpace = null;

    private IEnumerable<string> Fields => new[] { Url, Text, Title }.OfType<string>().Where(f => !string.IsNullOrWhiteSpace(f));

    /// <summary>What the owner sees when there is no video in it: one line of at most 500 characters.</summary>
    public string Shown
    {
        get
        {
            var line = string.Join(' ', Pieces(Fields.FirstOrDefault() ?? string.Empty));
            return line.Length <= MaxShownLength ? line : line[..(char.IsHighSurrogate(line[MaxShownLength - 1]) ? MaxShownLength - 1 : MaxShownLength)];
        }
    }

    /// <summary>The first video that is linked in it.</summary>
    public YouTubeVideoId? FindVideo()
    {
        foreach (var piece in Fields.SelectMany(Pieces))
        {
            if (YouTubeVideoId.TryParse(piece.Trim(Punctuation.ToCharArray()), out var video))
            {
                return video;
            }
        }

        return null;
    }

    private static string[] Pieces(string field) => field.Split(AnyWhiteSpace, StringSplitOptions.RemoveEmptyEntries);
}
