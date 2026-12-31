using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Winnow.TestSupport;
using Winnow.Web.Api.Contracts;

namespace Winnow.Web.Tests.Search;

/// <summary>Tags in <c>searchItems</c>, and the operation <c>searchTags</c> (specs/009-library-search/contracts/api.md).</summary>
public sealed class TagSearchTests : IDisposable
{
    private static readonly InventedGist[] Library =
    [
        new("Rye bread", Tags: ["baking", "bread"], Verdict: "watch"),
        new("Sourdough", Tags: ["baking", "bread", "sourdough"], Verdict: "skim"),
        new("Glaciers", Tags: ["ice"], Verdict: "watch"),
        new("Old one", Verdict: "watch"),
        new("Failed", Done: false),
    ];

    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public TagSearchTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<string[]> FindAsync(object search) => [.. (await _browser.SearchAsync(search, Ct)).Items.Select(i => i.Video.Title!)];

    private async Task<TagsFound> TagsAsync(object search)
    {
        var response = await _browser.CallAsync(HttpMethod.Post, "/tags/search", search, Ct);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TagsFound>(Ct))!;
    }

    private static string Text(TagsFound found) => string.Join(", ", found.Tags.Select(t => $"{t.Name} {t.Count}"));

    [Fact]
    public async Task Gists_are_found_by_all_of_the_chosen_tags_together_with_words_and_verdicts()
    {
        await _app.StoreAsync(Library, cancellationToken: Ct);

        Assert.Equal(["Sourdough", "Rye bread"], await FindAsync(new { tags = new[] { "baking" } }));
        Assert.Equal(["Sourdough"], await FindAsync(new { tags = new[] { "baking", "SOUR-DOUGH" } }));
        Assert.Equal(["Rye bread"], await FindAsync(new { tags = new[] { "bread" }, verdicts = new[] { "watch" } }));
        Assert.Equal(["Sourdough"], await FindAsync(new { tags = new[] { "bread" }, words = "sour" }));
        Assert.Empty(await FindAsync(new { tags = new[] { "nobody has this" } }));
        Assert.Equal(5, (await FindAsync(new { tags = Array.Empty<string>(), untagged = false })).Length);
        Assert.Equal(["Old one"], await FindAsync(new { untagged = true }));
        Assert.Empty(await FindAsync(new { untagged = true, words = "rye" }));
    }

    [Fact]
    public async Task The_tags_on_offer_are_those_of_what_was_found()
    {
        await _app.StoreAsync(Library, cancellationToken: Ct);

        var all = await TagsAsync(new { });
        Assert.Equal("baking 2, bread 2, ice 1, sourdough 1", Text(all));
        Assert.Equal((4, 1), (all.Total, all.Untagged));

        var chosen = await TagsAsync(new { tags = new[] { "sourdough" } });
        Assert.Equal("baking 1, bread 1, sourdough 1", Text(chosen)); // the chosen one is among them
        Assert.Equal((3, 0), (chosen.Total, chosen.Untagged));

        Assert.Equal("baking 1, bread 1, ice 1", Text(await TagsAsync(new { verdicts = new[] { "watch" } })));
        Assert.Equal("ice 1", Text(await TagsAsync(new { words = "glac" })));
        var without = await TagsAsync(new { untagged = true });
        Assert.Equal((0, 1), (without.Total, without.Untagged));
    }

    [Fact]
    public async Task They_can_be_narrowed_by_typing_and_cut_while_the_number_of_all_is_known()
    {
        await _app.StoreAsync(Library, cancellationToken: Ct);

        var some = await TagsAsync(new { like = "B" });
        Assert.Equal("baking 2, bread 2", Text(some));
        Assert.Equal((2, 1), (some.Total, some.Untagged));

        var first = await TagsAsync(new { limit = 1 });
        Assert.Equal("baking 2", Text(first));
        Assert.Equal((4, 1), (first.Total, first.Untagged));

        await _app.StoreAsync(Enumerable.Range(0, 24).Select(n => new InventedGist($"Number {n}", Tags: [.. Enumerable.Range(0, 5).Select(m => $"tag {n} {(char)('a' + m)}")])), firstNumber: 100, Ct);
        var many = await TagsAsync(new { });
        Assert.Equal((50, 124), (many.Tags.Count, many.Total));
        Assert.Equal(100, (await TagsAsync(new { limit = 100 })).Tags.Count);
    }

    [Theory]
    [InlineData("""{"tags": "Secretword"}""", "tags")]
    [InlineData("""{"tags": [{"Secretword": 1}]}""", "tags")]
    [InlineData("""{"tags": ["baking", null]}""", "tags")]
    [InlineData("""{"tags": ["baking"], "untagged": true}""", "untagged")]
    [InlineData("""{"untagged": "Secretword"}""", "untagged")]
    [InlineData("""{"verdicts": ["Secretword"]}""", "verdicts")]
    [InlineData("""{"words": ["Secretword"]}""", "words")]
    [InlineData("""{"Secretword": tru}""", "JSON")]
    public async Task A_wrong_filter_is_refused_by_both_operations_without_repeating_it(string body, string names)
    {
        foreach (var path in new[] { "items", "tags" })
        {
            await IsRefusedAsync(path, body, names);
        }
    }

    [Theory]
    [InlineData("""{"like": 5}""", "like")]
    [InlineData("""{"limit": 0}""", "limit")]
    [InlineData("""{"limit": 101}""", "limit")]
    [InlineData("""{"limit": "Secretword"}""", "limit")]
    [InlineData("null", "JSON")]
    public Task What_only_the_tags_have_is_checked_as_well(string body, string names) => IsRefusedAsync("tags", body, names);

    [Fact]
    public async Task What_is_too_long_is_refused_and_the_most_that_is_allowed_is_not()
    {
        await _app.StoreAsync(Library, cancellationToken: Ct);
        string Tags(int count, int length) => JsonSerializer.Serialize(new { tags = Enumerable.Repeat("Secretword".PadRight(length, 'x'), count) });

        foreach (var path in new[] { "items", "tags" })
        {
            await IsRefusedAsync(path, Tags(21, 10), "tags");
            await IsRefusedAsync(path, Tags(1, 101), "tags");
            await IsRefusedAsync(path, JsonSerializer.Serialize(new { words = new string('x', 1001) }), "words");
        }

        await IsRefusedAsync("tags", JsonSerializer.Serialize(new { like = new string('x', 101) }), "like");
        Assert.Empty(await FindAsync(new { tags = Enumerable.Repeat(new string('x', 100), 20) }));
        Assert.Empty((await TagsAsync(new { like = new string('x', 100) })).Tags);
    }

    private async Task IsRefusedAsync(string path, string body, string names)
    {
        var response = await _browser.PostAsync($"/api/v1/{path}/search", new StringContent(body, Encoding.UTF8, "application/json"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("invalid_request", problem.GetProperty("code").GetString());
        Assert.Contains(names, problem.GetProperty("detail").GetString());
        Assert.DoesNotContain("Secretword", problem.GetRawText());
    }
}
