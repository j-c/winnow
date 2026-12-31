using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Search;

namespace Winnow.Core.Tests.Search;

/// <summary>Short ways to make what a search reads.</summary>
internal static class SearchTestData
{
    public static readonly DateTimeOffset At = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

    public static ItemState State(string id, ItemStatus status = ItemStatus.Done, int minute = 0, bool additions = true) => new(id, status, At.AddMinutes(minute), additions);

    public static ItemTexts Texts(string id, string? title = null, string? channel = null, GistTexts? gist = null) => new(id, title, channel, gist);

    public static GistTexts Gist(
        string tldr = "", IReadOnlyList<KeyPointTexts>? points = null, IReadOnlyList<Addition>? additions = null, IReadOnlyList<string>? tags = null) =>
        new(tldr, points ?? [], additions, [.. (tags ?? []).Select(t => new TagText(t, Winnow.Core.Tags.TagRules.KeyOf(t)))]);

    /// <summary>An index of finished gists that have only a title, with the IDs "1", "2" and so on.</summary>
    public static LibraryIndex Titles(params string[] titles) => IndexOf([.. titles.Select((t, i) => Texts($"{i + 1}", t, gist: Gist()))]);

    public static LibraryIndex IndexOf(params ItemTexts[] items) =>
        LibraryIndex.Empty.With([.. items.Select(i => State(i.Id))], items.ToDictionary(i => i.Id));

    public static string Find(this LibraryIndex index, string words) => string.Join(' ', index.Find(new Filter(TypedWords.Read(words))).Exact);
}
