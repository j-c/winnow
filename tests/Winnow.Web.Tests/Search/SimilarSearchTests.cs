using System.Net;
using System.Net.Http.Json;
using System.Text;
using Winnow.TestSupport;
using Winnow.Web.Api.Contracts;

namespace Winnow.Web.Tests.Search;

/// <summary><c>match</c> in both operations, and the number of similar ones in every answer (specs/009-library-search/contracts/api.md).</summary>
public sealed class SimilarSearchTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public SimilarSearchTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string[] TitlesOf(ItemsFound found) => [.. found.Items.Select(i => i.Video.Title!)];

    [Fact]
    public async Task Each_list_has_its_own_older_ones_and_every_answer_has_both_numbers()
    {
        await _app.StoreAsync(Enumerable.Range(1, 9).Select(n => new InventedGist(n % 3 == 0 ? $"Glacier {n}" : $"Glaicer {n}")), cancellationToken: Ct);

        foreach (var (match, expected) in new[] { ("exact", new[] { 9, 6, 3 }), ("similar", [8, 7, 5, 4, 2, 1]) })
        {
            List<string> titles = [];
            string? cursor = null;
            do
            {
                var page = await _browser.SearchAsync(new { words = "glacier", match, cursor, limit = 2 }, Ct);
                Assert.Equal(new FoundCount(3, 6), page.Found);
                titles.AddRange(TitlesOf(page));
                cursor = page.NextCursor;
            }
            while (cursor is not null);
            Assert.Equal(expected, titles.Select(t => int.Parse(t[^1..], System.Globalization.CultureInfo.InvariantCulture)));
        }

        Assert.Equal(3, (await _browser.SearchAsync(new { words = "glacier" }, Ct)).Items.Count); // exact ones, when nothing is said
    }

    [Fact]
    public async Task One_item_is_in_the_list_that_it_belongs_to_and_in_no_other()
    {
        var ids = await _app.StoreAsync([new("Glacier"), new("Glaicer"), new("Tides")], cancellationToken: Ct);

        async Task<(int, FoundCount)> AskAsync(string id, string match)
        {
            var found = await _browser.SearchAsync(new { words = "glacier", match, item = id }, Ct);
            return (found.Items.Count, found.Found);
        }

        Assert.Equal((1, new FoundCount(1, 0)), await AskAsync(ids[0], "exact"));
        Assert.Equal((0, new FoundCount(1, 0)), await AskAsync(ids[0], "similar"));
        Assert.Equal((0, new FoundCount(0, 1)), await AskAsync(ids[1], "exact"));
        Assert.Equal((1, new FoundCount(0, 1)), await AskAsync(ids[1], "similar"));
        Assert.Equal((0, new FoundCount(0, 0)), await AskAsync(ids[2], "similar"));
    }

    [Fact]
    public async Task Verdicts_and_tags_narrow_the_similar_ones_as_well()
    {
        await _app.StoreAsync(
            [new("Glaicer one", Verdict: "watch", Tags: ["ice"]), new("Glaicer two", Verdict: "skip", Tags: ["ice"]), new("Glaicer three", Verdict: "watch"), new("Glacier", Verdict: "watch", Tags: ["ice", "alps"])],
            cancellationToken: Ct);

        var found = await _browser.SearchAsync(new { words = "glacier", match = "similar", verdicts = new[] { "watch" }, tags = new[] { "ice" } }, Ct);
        Assert.Equal(["Glaicer one"], TitlesOf(found));
        Assert.Equal(new FoundCount(1, 1), found.Found);
        Assert.Equal(new FoundCount(3, 0), (await _browser.SearchAsync(new { tags = new[] { "ice" }, match = "similar" }, Ct)).Found); // without words all are exact
        Assert.Equal(["Glaicer three"], TitlesOf(await _browser.SearchAsync(new { words = "glacier", match = "similar", untagged = true }, Ct)));
    }

    [Fact]
    public async Task The_tags_are_those_of_the_exact_ones_or_of_all()
    {
        await _app.StoreAsync([new("Glaicer", Tags: ["ice", "typing"]), new("Glacier", Tags: ["ice"]), new("Glaicer again")], cancellationToken: Ct);

        async Task<string> TagsAsync(object search)
        {
            var found = (await (await _browser.CallAsync(HttpMethod.Post, "/tags/search", search, Ct)).Content.ReadFromJsonAsync<TagsFound>(Ct))!;
            return $"{string.Join(", ", found.Tags.Select(t => $"{t.Name} {t.Count}"))}; {found.Total}, {found.Untagged}";
        }

        Assert.Equal("ice 1; 1, 0", await TagsAsync(new { words = "glacier" }));
        Assert.Equal("ice 1; 1, 0", await TagsAsync(new { words = "glacier", match = "exact" }));
        Assert.Equal("ice 2, typing 1; 2, 1", await TagsAsync(new { words = "glacier", match = "all" }));
    }

    [Theory]
    [InlineData("items", "all")]
    [InlineData("items", "Secretword")]
    [InlineData("items", "")]
    [InlineData("tags", "similar")]
    [InlineData("tags", "Secretword")]
    public async Task Another_match_is_refused_without_repeating_it(string path, string match)
    {
        var refused = await _browser.PostAsync($"/api/v1/{path}/search", new StringContent($$"""{"match": "{{match}}"}""", Encoding.UTF8, "application/json"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        var text = await refused.Content.ReadAsStringAsync(Ct);
        Assert.Contains("match can be exact or", text);
        Assert.DoesNotContain("Secretword", text);
    }
}
