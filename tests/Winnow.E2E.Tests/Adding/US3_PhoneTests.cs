using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Adding;

/// <summary>US3 of 008: sharing from a phone when Winnow asks who the owner is.</summary>
public sealed class US3_PhoneTests : AddingTest
{
    private readonly Protection _protection = new();

    protected override string Through(string address) => _protection.Through(address);

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _protection.DisposeAsync();
    }

    /// <summary>
    /// A phone with an installed Winnow that is not open. What is shared comes from no page of Winnow, so no rule of a page keeps the form
    /// from being led on to a provider. This empty page has none either.
    /// </summary>
    private async Task<IPage> TakePhoneAsync(string engine, string how)
    {
        await _protection.ProtectAsync(App, how);
        var context = await NewContextAsync(engine, Screens.Named(Screens.Phone).Options(engine));
        await _protection.LetThroughAsync(context);
        await context.RouteAsync(Address + "/phone", route => route.FulfillAsync(new() { ContentType = "text/html", Body = "<title>A phone</title>" }));
        var page = await context.NewPageAsync();
        await page.GotoAsync("/phone");
        return page;
    }

    [Theory]
    [EveryEngine(Protection.Form)]
    [EveryEngine(Protection.Asks)]
    [EveryEngine(Protection.Knows)]
    public async Task US3_S1_With_a_session_a_shared_video_is_added_without_a_question(string engine, string how)
    {
        var page = await TakePhoneAsync(engine, how);
        await page.GotoAsync("/");
        await Protection.SignInAsync(page, how);
        await Expect(page.GetByText("Nothing here yet.")).ToBeVisibleAsync();
        await page.GotoAsync("/phone");

        await ShareAsync(page, $"https://youtu.be/{Video}");

        await Expect(Said(page)).ToHaveTextAsync(Added);
        Assert.Equal([Video], await VideosAsync());
        Assert.Equal(["same-origin"], App.Origins);
    }

    [Theory]
    [EveryEngine(Protection.Form, "same-origin")]
    [EveryEngine(Protection.Asks, "cross-site")]
    [EveryEngine(Protection.Knows, "cross-site")]
    public async Task US3_S2_Without_a_session_that_video_is_added_after_the_sign_in(string engine, string how, string saidAfterwards)
    {
        var page = await TakePhoneAsync(engine, how);

        await ShareAsync(page, $"https://youtu.be/{Video}?si=tracking", "A shared film");
        await Protection.SignInAsync(page, how);

        await Expect(Said(page)).ToHaveTextAsync(Added);
        await ExpectLibraryAsync(page);
        await Expect(Rows(page)).ToHaveCountAsync(1);
        Assert.Equal([Video], await VideosAsync());
        Assert.Equal(["same-origin", saidAfterwards], App.Origins); // the second alone would look like a foreign website
        Assert.DoesNotContain(await page.Context.CookiesAsync([Address]), c => c.Name.EndsWith("winnow.add", StringComparison.Ordinal));
        await page.ReloadAsync();
        await Expect(Rows(page)).ToHaveCountAsync(1);
        Assert.Equal(2, App.Origins.Count);
    }

    [Theory]
    [EveryEngine(Protection.Form)]
    [EveryEngine(Protection.Asks)]
    public async Task US3_S4_Without_the_sign_in_nothing_is_added_and_nothing_to_be_seen(string engine, string how)
    {
        var page = await TakePhoneAsync(engine, how);
        await App.SeedGistAsync(Video, "A private title", cancellationToken: Ct);
        List<string> seen = [];

        foreach (var video in new[] { Video, OtherVideo })
        {
            await page.GotoAsync("/phone");
            await ShareAsync(page, $"https://youtu.be/{video}");
            await Protection.ExpectQuestionAsync(page, how);
            await Expect(page.GetByRole(AriaRole.Button)).ToBeVisibleAsync(); // the last thing on it
            seen.Add(await page.Locator("body").TextContentAsync() ?? string.Empty); // what is visible has other spaces until its styles are there
        }

        Assert.Equal(seen[0], seen[1]); // a known video is no different
        Assert.DoesNotContain("A private title", seen[0]);
        await page.GotoAsync("/phone"); // from the provider and straight back to it is too much for Playwright in WebKit: its driver ends
        await page.GotoAsync("/");
        await Protection.ExpectQuestionAsync(page, how);
        Assert.Equal([Video], await VideosAsync());
        Assert.Empty(App.Captions.Fetched);
    }

    /// <summary>With Winnow's own form: <see cref="ForeignPageTests"/>.</summary>
    [Theory]
    [EveryEngine(Protection.Asks)]
    [EveryEngine(Protection.Knows)]
    public async Task US3_S5_What_a_website_sends_is_only_asked_about_after_the_sign_in(string engine, string how)
    {
        await using var foreign = new ForeignSite();
        await foreign.StartAsync();
        var page = await TakePhoneAsync(engine, how);
        await page.Context.RouteAsync(foreign.Address + "**", route => route.ContinueAsync());
        await page.GotoAsync(foreign.Address);

        await page.EvaluateAsync("address => { setTimeout(() => location.assign(address)) }", $"{Address}/add?url={Uri.EscapeDataString(Link)}");
        await Protection.SignInAsync(page, how);

        await Expect(Said(page)).ToHaveTextAsync(WhoSentIt);
        await Expect(Field(page)).ToHaveValueAsync(Link);
        Assert.Empty(await VideosAsync());
        Assert.Equal(["cross-site"], App.Origins);
    }
}
