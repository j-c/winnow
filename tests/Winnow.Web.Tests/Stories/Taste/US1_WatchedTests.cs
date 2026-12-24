using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Taste;

/// <summary>The watched mark (003 FR-005, research R15).</summary>
public sealed class US1_WatchedTests : IDisposable
{
    private readonly WinnowAppFactory _app = new();
    private readonly HttpClient _browser;

    public US1_WatchedTests() => _browser = _app.CreateBrowser();

    public void Dispose()
    {
        _browser.Dispose();
        _app.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<DateTimeOffset?> WatchedAtAsync(string id) => (await _app.Services.GetRequiredService<IItemRepository>().GetAsync(id, Ct))!.WatchedAt;

    [Fact]
    public async Task It_is_set_by_opening_removed_by_hand_and_set_again_by_opening_again()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: [], cancellationToken: Ct);

        var opened = await _browser.TapAsync($"/items/{id}/watched", Ct, ("watched", "true"));
        Assert.Equal(HttpStatusCode.NoContent, opened.StatusCode);
        Assert.NotNull(await WatchedAtAsync(id));

        await _browser.TapAsync($"/items/{id}/watched", Ct); // an unchecked box sends nothing
        Assert.Null(await WatchedAtAsync(id));

        await _browser.TapAsync($"/items/{id}/watched", Ct, ("watched", "true"));
        Assert.NotNull(await WatchedAtAsync(id));
        Assert.Equal(HttpStatusCode.NotFound, (await _browser.TapAsync("/items/01JD0000000000000000000000/watched", Ct, ("watched", "true"))).StatusCode);
    }

    [Fact]
    public async Task Every_link_to_the_video_stays_a_plain_link_and_is_noticed()
    {
        var id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: [], cancellationToken: Ct);

        var html = await _browser.PageAsync($"/items/{id}", Ct);

        var links = Regex.Matches(html, "<a [^>]*href=\"https://www\\.youtube\\.com/watch[^>]*>").Select(m => m.Value).ToList();
        Assert.True(links.Count > 60, "the title link, three key points and every caption line");
        Assert.All(links, l => Assert.Contains($"data-opens=\"{id}\"", l));
        Assert.Contains("/js/opened.js", html);
        Assert.Contains("a[data-opens]", await _browser.GetStringAsync("/js/opened.js", Ct));
    }
}
