using System.Net;
using System.Text.Json;
using Winnow.TestSupport;
using Winnow.Web.Api.Contracts;

namespace Winnow.Web.Tests.Search;

/// <summary>The operation <c>searchItems</c> with verdicts (009 FR-009).</summary>
public sealed class VerdictSearchTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public VerdictSearchTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string? Shown(ItemSummary row) => row.OwnersVerdict ?? row.Verdict;

    [Theory]
    [InlineData("watch")]
    [InlineData("skim", "skip")]
    [InlineData("skip", "skim", "watch")]
    [InlineData("skim", "skim")]
    [InlineData()]
    public async Task The_verdicts_find_the_rows_that_show_one_of_them(params string[] verdicts)
    {
        await _app.StoreAsync(InventedLibrary.Make(90), cancellationToken: Ct);
        var all = (await _browser.SearchAsync(new { limit = 100 }, Ct)).Items;

        var found = await _browser.SearchAsync(new { verdicts, limit = 100 }, Ct);

        var expected = all.Where(row => verdicts.Length == 0 || verdicts.Contains(Shown(row))).Select(row => row.Id).ToList();
        Assert.Equal(expected, found.Items.Select(row => row.Id));
        Assert.Equal(expected.Count, found.Found.Exact);
        Assert.True(verdicts.Length == 0 ? all.Any(row => Shown(row) is null) : expected.Count is > 5 and < 90, "The invented library should have some of each.");
    }

    [Fact]
    public async Task Words_and_verdicts_are_both_needed()
    {
        var ids = await _app.StoreAsync(
            [new("Rye bread", Verdict: "watch"), new("White bread", Verdict: "skip"), new("Glaciers", Verdict: "watch"), new("Bread and salt", Verdict: "skip", OwnersVerdict: "watch")],
            cancellationToken: Ct);

        var found = await _browser.SearchAsync(new { words = "bread", verdicts = new[] { "watch" } }, Ct);

        Assert.Equal([ids[3], ids[0]], found.Items.Select(row => row.Id));
        Assert.Equal(2, found.Found.Exact);
    }

    [Fact]
    public async Task A_rating_counts_for_the_very_next_search()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", "Rye bread", verdict: "skip", cancellationToken: Ct);
        Assert.Single((await _browser.SearchAsync(new { verdicts = new[] { "skip" } }, Ct)).Items);

        (await _browser.RateAsync(id, "watch", Ct)).EnsureSuccessStatusCode();

        Assert.Empty((await _browser.SearchAsync(new { verdicts = new[] { "skip" } }, Ct)).Items);
        Assert.Equal("watch", Assert.Single((await _browser.SearchAsync(new { verdicts = new[] { "watch" } }, Ct)).Items).OwnersVerdict);
    }

    [Theory]
    [InlineData("""["Secretword"]""")]
    [InlineData("""["watch", "Watch"]""")]
    [InlineData("""["watch", null]""")]
    [InlineData("""["watch", ""]""")]
    [InlineData("""["watch,skim"]""")]
    [InlineData("""[1]""")]
    [InlineData("\"watch\"")]
    public async Task An_unknown_verdict_is_refused_without_being_repeated(string verdicts)
    {
        var response = await _browser.CallAsync(HttpMethod.Post, "/items/search", new { verdicts = JsonDocument.Parse(verdicts).RootElement }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadAsStringAsync(Ct);
        Assert.Contains("invalid_request", problem);
        Assert.Contains("verdicts", problem);
        Assert.DoesNotContain("Secretword", problem);
    }
}
