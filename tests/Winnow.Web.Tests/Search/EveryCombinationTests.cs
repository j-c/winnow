using System.Net.Http.Json;
using Winnow.TestSupport;
using Winnow.Web.Api.Contracts;

namespace Winnow.Web.Tests.Search;

/// <summary>
/// SC-005: whatever is combined, exactly the gists that fit are found, and the numbers and tags are right. What fits is decided here a second
/// time, in the simplest way and from the invented gists themselves.
/// </summary>
public sealed class EveryCombinationTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public EveryCombinationTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly string[] Tags = ["craft", "science", "sourdough", "c#"];

    /// <summary>None, each alone, and each two of them.</summary>
    private static IEnumerable<string[]> SomeTags() =>
        [[], .. Tags.Select(t => new[] { t }), .. Tags.SelectMany((one, n) => Tags.Skip(n + 1).Select(other => new[] { one, other }))];

    /// <summary>Everything of a gist that is searched, in lower case. An advert is not.</summary>
    private static string TextOf(InventedGist gist) => string.Join('\n', new[]
    {
        [gist.Title, gist.Channel],
        gist.Done ? [gist.Tldr, .. gist.Tags ?? [], .. (gist.KeyPoints ?? []).SelectMany(k => new[] { k.Text, k.Quote })] : Array.Empty<string?>(),
        [.. (gist.Additions ?? []).Where(a => !a.What.Contains("advert", StringComparison.Ordinal)).Select(a => a.What)],
    }.SelectMany(texts => texts)).ToLowerInvariant();

    [Theory]
    [InlineData("")]
    [InlineData("sourdough")] // in titles, tags, key points and quotes
    [InlineData("umbrellas")] // only in adverts
    public async Task SC005_Exactly_what_fits_is_found_for_every_combination(string word)
    {
        var library = InventedLibrary.Make(InventedLibrary.SeveralPages);
        await _app.StoreAsync(library, cancellationToken: Ct);
        var newestFirst = library.Reverse().ToList();
        string[] all = ["watch", "skim", "skip"];
        var found = 0;

        foreach (var verdicts in Enumerable.Range(0, 8).Select(n => all.Where((_, bit) => (n >> bit) % 2 == 1).ToArray()))
        {
            foreach (var (tags, untagged) in SomeTags().Select(t => (t, false)).Append(([], true)))
            {
                var expected = newestFirst
                    .Where(g => word.Length == 0 || TextOf(g).Contains(word, StringComparison.Ordinal))
                    .Where(g => verdicts.Length == 0 || (g.Done && verdicts.Contains(g.OwnersVerdict ?? g.Verdict)))
                    .Where(g => tags.All(t => g.Done && g.Tags!.Contains(t)))
                    .Where(g => !untagged || (g.Done && g.Tags!.Count == 0))
                    .ToList();
                var what = $"'{word}', {string.Join('+', verdicts)}, {string.Join('+', tags)}, {untagged}";

                List<string> titles = [];
                string? cursor = null;
                do
                {
                    var page = await _browser.SearchAsync(new { words = word, verdicts, tags, untagged, cursor, limit = 17 }, Ct);
                    Assert.True(page.Found.Exact == expected.Count, $"{what}: {page.Found.Exact} instead of {expected.Count}");
                    titles.AddRange(page.Items.Select(i => i.Video.Title!));
                    cursor = page.NextCursor;
                }
                while (cursor is not null);
                Assert.True(expected.Select(g => g.Title).SequenceEqual(titles), $"{what}: {string.Join(", ", titles)}");
                found += titles.Count;

                var offered = await (await _browser.CallAsync(HttpMethod.Post, "/tags/search", new { words = word, verdicts, tags, untagged, limit = 100 }, Ct)).Content.ReadFromJsonAsync<TagsFound>(Ct);
                var done = expected.Where(g => g.Done).ToList();
                var counts = done.SelectMany(g => g.Tags!).CountBy(t => t).ToDictionary();
                Assert.Equal(counts, offered!.Tags.ToDictionary(t => t.Name, t => t.Count));
                Assert.Equal(offered.Tags.OrderByDescending(t => t.Count).Select(t => t.Count), offered.Tags.Select(t => t.Count));
                Assert.Equal((counts.Count, done.Count(g => g.Tags!.Count == 0)), (offered.Total, offered.Untagged));
            }
        }

        Assert.Equal(word == "umbrellas", found == 0); // or the test would prove nothing
    }
}
