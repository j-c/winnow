using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Taste;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests;

/// <summary>Spec 003 US1 in a real browser on a phone-sized screen.</summary>
[Trait("Category", "Playwright")]
public sealed class Taste_US1_RateTests : IAsyncLifetime
{
    private readonly WinnowAppFactory _app = new();
    private readonly ManualResetEventSlim _gate = new(false);
    private PlaywrightHost? _host;
    private IPage _page = null!;
    private string _id = null!;

    public async ValueTask InitializeAsync()
    {
        _host = await PlaywrightHost.StartAsync();
        _app.UseKestrel(0);
        _app.StartServer();
        _id = await _app.SeedGistAsync("aaaaaaaaaaa", additions: [], verdict: "skip", reason: "The old reason.");
        _page = await _host.NewPhonePageAsync();
        await _page.Context.RouteAsync("https://www.youtube.com/**", r => r.FulfillAsync(new RouteFulfillOptions { Body = "the video", ContentType = "text/html" }));
        await _page.GotoAsync($"{_app.ServerAddress}/items/{_id}");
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

    private Task<Rating?> RatingAsync() => _app.Services.GetRequiredService<ITasteRepository>().GetRatingAsync(_id, default);

    private async Task<Item> ItemAsync() => (await _app.Services.GetRequiredService<IItemRepository>().GetAsync(_id, default))!;

    private static async Task UntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(15);
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "It took too long.");
            await Task.Delay(25);
        }
    }

    [Fact]
    public async Task SC001_Agree_with_one_tap_correct_with_one_and_give_reasons_with_one_each_without_leaving_the_gist()
    {
        await _page.EvaluateAsync("window.notReloaded = true");

        await Button("Agree").TapAsync();
        await _page.GetByText("You said:").WaitForAsync();
        Assert.Equal(Verdict.Skip, (await RatingAsync())!.Verdict);

        await Button("Watch").TapAsync();
        await Assertions.Expect(_page.Locator(".you-said")).ToContainTextAsync("Worth watching");

        // Two reasons in quick succession: both have to arrive.
        await _page.GetByText("Needed the detail").TapAsync();
        await _page.GetByText("The gist was enough").TapAsync();
        await UntilAsync(async () => (await RatingAsync())!.Reasons.Count == 2);
        await _page.GetByText("I watched it").TapAsync();
        await UntilAsync(async () => (await ItemAsync()).WatchedAt is not null);

        Assert.True(await _page.EvaluateAsync<bool>("window.notReloaded === true"));
        Assert.Equal($"{_app.ServerAddress}/items/{_id}", _page.Url);
        Assert.True(await _page.EvaluateAsync<bool>("document.documentElement.scrollWidth <= document.documentElement.clientWidth"), "no sideways scrolling");
        var small = await _page.EvaluateAsync<string[]>(
            "[...document.querySelectorAll('.rating button, .rating .chip, .rating textarea')].map(e => ({ e, h: e.getBoundingClientRect().height })).filter(x => x.h > 0 && x.h < 43.5).map(x => x.e.textContent)");
        Assert.Empty(small);

        await _page.ReloadAsync();
        Assert.Equal(2, await _page.Locator("input[name=reasons]:checked").CountAsync());
        Assert.True(await _page.Locator("input[name=watched]").IsCheckedAsync());
        await Button("Remove my rating").TapAsync();
        await Button("Agree").WaitForAsync();
        Assert.Null(await RatingAsync());
    }

    [Theory]
    [InlineData(".item-meta a[data-opens]:text('Watch on YouTube')")]
    [InlineData("#kp-2 a.time")]
    [InlineData(".segments li:nth-child(5) a.time")]
    public async Task Opening_the_video_follows_the_plain_link_and_marks_it_as_watched(string link)
    {
        await Button("Agree").TapAsync();
        await _page.GetByText("You said:").WaitForAsync();
        if (link.StartsWith(".segments", StringComparison.Ordinal))
        {
            await _page.Locator(".transcript summary").TapAsync();
        }

        var video = await _page.Context.RunAndWaitForPageAsync(() => _page.Locator(link).TapAsync());

        Assert.StartsWith("https://www.youtube.com/watch?v=aaaaaaaaaaa", video.Url);
        await UntilAsync(async () => (await ItemAsync()).WatchedAt is not null);
        await Assertions.Expect(_page.Locator("input[name=watched]")).ToBeCheckedAsync();
        Assert.Equal(Verdict.Skip, (await RatingAsync())!.Verdict);
    }

    [Fact]
    public async Task Words_are_saved_and_what_is_being_typed_survives_a_new_suggestion()
    {
        await Button("Skim").Or(Button("Should be Skim")).TapAsync();
        await _page.GetByText("You said:").WaitForAsync();
        _app.Llm.ReturnsVerdictAfter(_gate, "watch", "The new reason.");
        await _page.GetByText("Suggest again").TapAsync();
        await _page.GetByText("Making a new suggestion…").WaitForAsync();

        var words = _page.GetByLabel("In your own words");
        await words.TapAsync();
        await _page.Keyboard.TypeAsync("half a sen");
        _gate.Set();
        await _page.GetByText("The new reason.").WaitForAsync();

        // Still in the field, with the cursor where it was: typing just goes on.
        await _page.Keyboard.TypeAsync("tence");
        await Assertions.Expect(words).ToHaveValueAsync("half a sentence");
        await words.BlurAsync();
        await UntilAsync(async () => (await RatingAsync())?.Words == "half a sentence");
        Assert.Equal(Verdict.Skim, (await RatingAsync())!.Verdict);
    }

    [Fact]
    public async Task Words_are_saved_also_when_the_gist_was_redrawn_after_the_last_letter()
    {
        await Button("Should be Skim").TapAsync();
        await _page.GetByText("You said:").WaitForAsync();
        _app.Llm.ReturnsVerdictAfter(_gate, "watch", "The new reason.");
        await _page.GetByText("Suggest again").TapAsync();
        await _page.GetByText("Making a new suggestion…").WaitForAsync();
        var words = _page.GetByLabel("In your own words");
        await words.TapAsync();
        await _page.Keyboard.TypeAsync("all of it");
        _gate.Set();
        await _page.GetByText("The new reason.").WaitForAsync();

        // The text was put back by a script, which browsers do not report as a change.
        await words.BlurAsync();

        await UntilAsync(async () => (await RatingAsync())?.Words == "all of it");
        await _page.ReloadAsync();
        await Assertions.Expect(words).ToHaveValueAsync("all of it");
    }

    [Fact]
    public async Task Words_are_saved_also_when_the_field_is_left_the_moment_the_gist_was_redrawn()
    {
        await Button("Should be Skim").TapAsync();
        await _page.GetByText("You said:").WaitForAsync();
        _app.Llm.ReturnsVerdictAfter(_gate, "watch", "The new reason.");
        await _page.GetByText("Suggest again").TapAsync();
        await _page.GetByText("Making a new suggestion…").WaitForAsync();
        await _page.GetByLabel("In your own words").TapAsync();
        await _page.Keyboard.TypeAsync("all of it");

        // Runs right after the update has been drawn, before any timer: no tap from here could be as quick.
        await _page.EvaluateAsync(
            """
            new MutationObserver((_, observer) => {
              if (!document.body.innerText.includes('The new reason.')) { return; }
              observer.disconnect();
              window.leftWith = document.activeElement.value;
              document.activeElement.blur();
            }).observe(document.body, { childList: true, subtree: true });
            """);
        _gate.Set();

        await UntilAsync(async () => (await RatingAsync())?.Words == "all of it");
        Assert.Equal("all of it", await _page.EvaluateAsync<string>("window.leftWith"));
    }
}
