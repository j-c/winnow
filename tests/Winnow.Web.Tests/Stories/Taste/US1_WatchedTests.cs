using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Winnow.Core.Abstractions;
using Winnow.TestSupport;

namespace Winnow.Web.Tests.Stories.Taste;

/// <summary>The watched mark (003 FR-005, research R15). That every link to the video sets it is tested in Winnow.E2E.Tests/Interface/US1_RateTests.cs.</summary>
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

        var opened = await _browser.SetWatchedAsync(id, true, Ct);
        Assert.Equal(HttpStatusCode.NoContent, opened.StatusCode);
        Assert.NotNull(await WatchedAtAsync(id));

        await _browser.SetWatchedAsync(id, false, Ct);
        Assert.Null(await WatchedAtAsync(id));

        await _browser.SetWatchedAsync(id, true, Ct);
        Assert.NotNull(await WatchedAtAsync(id));
        Assert.Equal(HttpStatusCode.NotFound, (await _browser.SetWatchedAsync("01JD0000000000000000000000", true, Ct)).StatusCode);
    }
}
