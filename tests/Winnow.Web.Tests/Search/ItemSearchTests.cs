using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Winnow.Core.Items;
using Winnow.TestSupport;
using Winnow.Web.Tests.Stories.Tags;

namespace Winnow.Web.Tests.Search;

/// <summary>The operation <c>searchItems</c> with words (specs/009-library-search/contracts/api.md).</summary>
public sealed class ItemSearchTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public ItemSearchTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<string[]> FindAsync(object search) => [.. (await _browser.SearchAsync(search, Ct)).Items.Select(i => i.Id)];

    private async Task<string> RawAsync(HttpMethod method, string path, object? body = null) =>
        await (await _browser.CallAsync(method, path, body, Ct)).Content.ReadAsStringAsync(Ct);

    [Fact]
    public async Task Words_find_the_gists_that_have_them_all_newest_first_with_their_number()
    {
        var ids = await _app.StoreAsync(
            [new("Rye bread", Tldr: "It rests long."), new("Glaciers", Tldr: "They rest too."), new("Crème brûlée", "B.B.C. of Nowhere", "No rest, no bread.")], cancellationToken: Ct);

        var found = await _browser.SearchAsync(new { words = "REST" }, Ct);

        Assert.Equal([ids[2], ids[1], ids[0]], found.Items.Select(i => i.Id));
        Assert.Equal(3, found.Found.Exact);
        Assert.Null(found.NextCursor);
        Assert.Equal([ids[2], ids[0]], await FindAsync(new { words = "bread rest" }));
        Assert.Equal([ids[2]], await FindAsync(new { words = "bbc creme brulee" }));
        Assert.Empty(await FindAsync(new { words = "bread glaciers" }));
        Assert.Equal(0, (await _browser.SearchAsync(new { words = "bread glaciers" }, Ct)).Found.Exact);
    }

    [Fact]
    public async Task The_rows_are_the_same_as_in_the_library()
    {
        await _app.StoreAsync(InventedLibrary.Make(30), cancellationToken: Ct);

        var all = JsonDocument.Parse(await RawAsync(HttpMethod.Get, "/items?limit=100")).RootElement.GetProperty("items");
        var found = JsonDocument.Parse(await RawAsync(HttpMethod.Post, "/items/search", new { words = "part", limit = 100 })).RootElement.GetProperty("items");

        Assert.Equal(30, all.GetArrayLength());
        Assert.Equal(all.GetRawText(), found.GetRawText());
    }

    [Fact]
    public async Task None_of_the_fields_gives_the_whole_library_and_marks_alone_are_no_words()
    {
        var ids = await _app.StoreAsync(InventedLibrary.Make(12), cancellationToken: Ct);

        foreach (var search in new object[] { new { }, new { words = "" }, new { words = " - … " }, new { words = (string?)null } })
        {
            var found = await _browser.SearchAsync(search, Ct);
            Assert.Equal(ids.Reverse(), found.Items.Select(i => i.Id));
            Assert.Equal(12, found.Found.Exact);
        }
    }

    [Fact]
    public async Task Every_page_comes_once_and_in_order_also_when_something_new_arrives_in_between()
    {
        var library = InventedLibrary.Make(60);
        var ids = await _app.StoreAsync(library, cancellationToken: Ct);
        var expected = ids.Where((_, i) => library[i].Title.Contains("beginners") || library[i].Title.Contains("sea")).Reverse().ToArray();
        List<string> seen = [];
        string? cursor = null;
        do
        {
            var page = await _browser.SearchAsync(new { words = "part b", limit = 4, cursor }, Ct);
            Assert.InRange(page.Items.Count, 1, 4);
            seen.AddRange(page.Items.Select(i => i.Id));
            if (cursor is null)
            {
                await _app.StoreAsync([new("Part of what came later: bread")], firstNumber: 500, Ct);
            }

            cursor = page.NextCursor;
        }
        while (cursor is not null);

        Assert.Equal((await FindAsync(new { words = "part b", limit = 100 })).Skip(1), seen);
        Assert.Equal(seen.Count, seen.Distinct().Count());
        Assert.True(expected.All(seen.Contains) && expected.Length > 4, "The invented library should have several pages of these.");
    }

    [Fact]
    public async Task One_item_can_be_asked_for()
    {
        var ids = await _app.StoreAsync([new("Rye bread"), new("Glaciers"), new("More bread")], cancellationToken: Ct);

        var fits = await _browser.SearchAsync(new { words = "bread", item = ids[0] }, Ct);
        Assert.Equal([ids[0]], fits.Items.Select(i => i.Id));
        Assert.Equal(1, fits.Found.Exact);

        foreach (var item in new[] { ids[1], "01K00000000000000000000000", "", "no ID at all" })
        {
            var no = await _browser.SearchAsync(new { words = "bread", item }, Ct);
            Assert.Empty(no.Items);
            Assert.Equal(0, no.Found.Exact);
        }

        await _browser.DeleteGistAsync(ids[0], Ct);
        Assert.Empty(await FindAsync(new { words = "bread", item = ids[0] }));
    }

    [Fact]
    public async Task A_gist_is_found_as_soon_as_it_is_finished()
    {
        var id = await _app.SubmitDoneAsync(_browser, "aaaaaaaaaaa", "A clip about tides", "The moon pulls.", Ct);

        Assert.Equal([id], await FindAsync(new { words = "moon tides" }));
        await _app.WaitForItemAsync(id, i => i.Status == ItemStatus.Done, Ct);
    }

    [Theory]
    [InlineData("{\"words\": 5}", "words")]
    [InlineData("{\"words\": [\"Secretword\"]}", "words")]
    [InlineData("{\"item\": {}}", "item")]
    [InlineData("{\"limit\": \"Secretword\"}", "limit")]
    [InlineData("{\"limit\": 0}", "limit")]
    [InlineData("{\"limit\": 101}", "limit")]
    [InlineData("{\"cursor\": \"Secretword\"}", "cursor")]
    [InlineData("{\"cursor\": \"\"}", "cursor")]
    [InlineData("{\"words\": \"Secretword", "words")]
    [InlineData("{\"Secretword\": tru}", "JSON")]
    [InlineData("Secretword", "JSON")]
    [InlineData("null", "JSON")]
    [InlineData("[]", "JSON")]
    [InlineData("", "JSON")]
    public async Task A_wrong_request_is_400_and_says_which_field_but_not_what_was_sent(string body, string names)
    {
        var response = await _browser.PostAsync("/api/v1/items/search", new StringContent(body, Encoding.UTF8, "application/json"), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal("invalid_request", problem.GetProperty("code").GetString());
        Assert.Contains(names, problem.GetProperty("detail").GetString());
        Assert.DoesNotContain("Secretword", problem.GetRawText());
    }

    [Fact]
    public async Task Words_can_have_a_thousand_characters()
    {
        var id = (await _app.StoreAsync([new("Rye bread")], cancellationToken: Ct))[0];

        Assert.Equal([id], await FindAsync(new { words = "bread".PadRight(1000) }));
        var tooLong = await _browser.CallAsync(HttpMethod.Post, "/items/search", new { words = "bread".PadRight(1001) }, Ct);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Contains("words", await tooLong.Content.ReadAsStringAsync(Ct));
    }
}
