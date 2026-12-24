using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Winnow.Core.Gists;
using Winnow.Core.Taste;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests;

/// <summary>Spec 003 US5 in a real browser on a phone-sized screen: start a check, follow it, read it.</summary>
[Trait("Category", "Playwright")]
public sealed class Taste_US5_CheckTests : IAsyncLifetime
{
    private readonly WinnowAppFactory _app = new();
    private readonly ManualResetEventSlim _gate = new(false);
    private PlaywrightHost? _host;
    private IPage _page = null!;

    public async ValueTask InitializeAsync()
    {
        _host = await PlaywrightHost.StartAsync();
        _app.UseKestrel(0);
        _app.StartServer();
        var ratings = _app.Services.GetRequiredService<RatingService>();
        for (var i = 0; i < 12; i++)
        {
            var id = await _app.SeedGistAsync($"video{i:000000}", $"A rather long title of the video with number {i:00} that needs two lines on a phone", additions: []);
            await ratings.RateAsync(id, new RatingInput(i < 3 ? Verdict.Watch : Verdict.Skip, [], null, null, null), default);
            _app.Time.Advance(TimeSpan.FromSeconds(1));
        }

        _app.Llm.JudgesBy = r => new VerdictOutput("Because.", r.UserContent.StartsWith("Ratings:", StringComparison.Ordinal) ? "skip" : "watch", [], false);
        _page = await _host.NewPhonePageAsync();
    }

    public async ValueTask DisposeAsync()
    {
        _gate.Set();
        if (_host is not null)
        {
            await _host.DisposeAsync();
        }

        _app.Dispose();
        _gate.Dispose();
    }

    private ILocator Button(string name) => _page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private async Task AssertFitsAsync()
    {
        Assert.True(await _page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"), "no sideways scrolling");
        Assert.Empty(await _page.EvaluateAsync<string[]>(
            "[...document.querySelectorAll('main button, main .button, main summary')].filter(e => e.offsetParent && e.getBoundingClientRect().height < 43.5).map(e => e.outerHTML)"));
    }

    [Fact]
    public async Task US5_Mobile_start_follow_and_read_a_check()
    {
        _app.Llm.ReturnsVerdictAfter(_gate, "watch", "Slow.");
        await _page.GotoAsync(_app.ServerAddress + "/taste");
        await _page.GetByRole(AriaRole.Link, new() { Name = "Check", Exact = true }).TapAsync();
        await _page.GetByText("It will judge 12 gists twice, with 24 model calls in all.").WaitForAsync();
        await AssertFitsAsync();

        await Button("Start").TapAsync();
        await _page.GetByText("Checking… 0 of 12").WaitForAsync();
        await AssertFitsAsync();
        await _page.EvaluateAsync("window.notReloaded = true");
        _gate.Set();
        await _page.GetByRole(AriaRole.Heading, new() { Name = "Result", Exact = true }).WaitForAsync();

        Assert.True(await _page.EvaluateAsync<bool>("window.notReloaded === true"));
        await Assertions.Expect(_page.Locator(".counts .total td")).ToHaveTextAsync(["3 of 12", "9 of 12"]);
        await Assertions.Expect(_page.Locator("#differences li")).ToHaveCountAsync(3);
        await _page.GetByText("Details").TapAsync();
        await _page.Locator("#check-details").WaitForAsync();
        await AssertFitsAsync();
        await Assertions.Expect(Button("Start")).ToBeVisibleAsync();
    }

    [Fact]
    public async Task US5_Mobile_a_check_that_the_live_progress_drew_can_be_stopped_and_started_again()
    {
        await _page.GotoAsync(_app.ServerAddress + "/taste/check");
        _app.Llm.ReturnsVerdict("watch").ReturnsVerdict("skip").ReturnsVerdictAfter(_gate, "watch", "Slow.");
        await Button("Start").TapAsync();
        await _page.GetByText("Checking… 1 of 12").WaitForAsync();

        await Button("Stop").TapAsync();
        await _page.GetByText("The last check was stopped after 1 of 12.").WaitForAsync();
        await AssertFitsAsync();
        await Button("Start").TapAsync();

        await _page.GetByRole(AriaRole.Heading, new() { Name = "Result", Exact = true }).WaitForAsync();
    }
}
