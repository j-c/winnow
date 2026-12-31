using Winnow.Core.Gists;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Search;

/// <summary><c>matches</c> in the answer of <c>searchItems</c> (specs/009-library-search/contracts/api.md).</summary>
public sealed class WhyFoundTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public WhyFoundTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Only_the_rows_of_this_page_that_need_it_say_why_they_were_found()
    {
        var ids = await _app.StoreAsync(
            [
                new("Old bread", Tldr: "With rye."),
                new("Tagged", Tags: ["home baking", "rye flour"]),
                new("A quote", KeyPoints: [new("<b>One</b>", 0, "they said: rye & more"), new("Two", 200, null), new("Three", 400, null)]),
                new("Watched", Additions: [new Addition(1, "Shows the rye.", AdditionKind.Substance)]),
                new("A point", KeyPoints: [new("Rye <i>rests</i>", 0, null), new("Two", 200, null), new("Three", 400, null)]),
                new("Rye bread"),
                new("Rye that failed", Done: false),
            ],
            cancellationToken: Ct);

        var found = await _browser.SearchAsync(new { words = "rye", limit = 6 }, Ct);

        Assert.Equal(6, found.Items.Count);
        Assert.Equal(
            [(ids[1], "tag", "rye flour", "rye"), (ids[2], "quote", "they said: rye & more", "rye"), (ids[3], "watching", "Shows the rye.", "rye"), (ids[4], "keyPoint", "Rye <i>rests</i>", "Rye")],
            found.Matches.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => (m.Key, m.Value.In, m.Value.Text, m.Value.Text.Substring(m.Value.Marks.Single().Start, m.Value.Marks.Single().Length))));

        var older = await _browser.SearchAsync(new { words = "rye", limit = 6, cursor = found.NextCursor }, Ct);
        Assert.Equal(("summary", "With rye."), (Assert.Single(older.Matches).Value.In, older.Matches[ids[0]].Text));
    }

    [Fact]
    public async Task Without_words_there_is_nothing_to_explain()
    {
        await _app.StoreAsync([new("Rye bread", Verdict: "watch", Tags: ["baking"])], cancellationToken: Ct);

        Assert.Empty((await _browser.SearchAsync(new { verdicts = new[] { "watch" }, tags = new[] { "baking" } }, Ct)).Matches);
        Assert.Empty((await _browser.SearchAsync(new { words = "nothing like it" }, Ct)).Matches);
    }

    [Fact]
    public async Task The_similar_ones_say_it_too()
    {
        var ids = await _app.StoreAsync([new("A walk", Tldr: "Over glaciers."), new("Glaciers")], cancellationToken: Ct);

        var found = await _browser.SearchAsync(new { words = "galcier", match = "similar" }, Ct);

        Assert.Equal(2, found.Items.Count);
        var why = Assert.Single(found.Matches);
        Assert.Equal((ids[0], "Over glaciers.", 5, 8), (why.Key, why.Value.Text, why.Value.Marks.Single().Start, why.Value.Marks.Single().Length));
    }
}
