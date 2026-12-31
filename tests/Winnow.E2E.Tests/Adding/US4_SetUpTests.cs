using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Adding;

/// <summary>
/// US4 of 008: the button is told where Winnow is (contracts/browser-button.md, "The set-up page"). The question of the browser itself is
/// tried by hand. Here it is answered by the test, which also sees what was asked for and given back.
/// </summary>
public sealed class US4_SetUpTests : ButtonTest
{
    private const string Ready = "Winnow answers. You can add videos now.";
    private const string Nobody = "http://localhost:9";
    private readonly ForeignSite _other = new();

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _other.DisposeAsync();
    }

    private static ILocator Answer(IPage page) => page.GetByRole(AriaRole.Status);

    private static async Task EnterAsync(IPage page, string address)
    {
        await Entered(page).FillAsync(address);
        await Entered(page).PressAsync("Enter");
    }

    private static Task<string[]> AskedForAsync(IPage page) => page.EvaluateAsync<string[]>("asked");

    private static Task<string[]> GivenBackAsync(IPage page) => page.EvaluateAsync<string[]>("givenBack");

    private async Task<string?> KeptAsync() => (await InButtonAsync("chrome.storage.local.get('address').then(kept => kept.address ?? '')")).GetString();

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task US4_S2_It_says_that_Winnow_answers_and_a_video_can_be_added(string engine)
    {
        _ = engine;
        await StartBrowserAsync(null);
        var page = await OpenSetUpAsync();
        await Expect(Entered(page)).ToBeFocusedAsync();

        await EnterAsync(page, $"  {Address}/items/01OLD ");

        await Expect(Answer(page)).ToHaveTextAsync(Ready);
        await Expect(Entered(page)).ToHaveValueAsync(Address);
        Assert.Equal(["http://127.0.0.1/*"], await AskedForAsync(page));
        Assert.Empty(await GivenBackAsync(page));
        await VisitAsync(OtherPage);
        await ExpectAsync(await ChooseAsync(Link), "Added to Winnow.", "Open");
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task US4_S1_The_address_that_it_was_downloaded_from_is_there_already(string engine)
    {
        _ = engine;
        StartApp(); // it has no address before
        await StartBrowserAsync(null, from: Address);
        await VisitAsync(VideoPage);
        var first = await Browser.RunAndWaitForPageAsync(() => InButtonAsync("void chrome.action.openPopup()"));
        await Expect(Entered(first)).ToHaveValueAsync(Address);
        Assert.Equal(string.Empty, await KeptAsync()); // it is not used before the owner says so
        Assert.Equal(0, Asked);
        var page = await OpenSetUpAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Use this address" }).ClickAsync();

        await Expect(Answer(page)).ToHaveTextAsync(Ready);
        Assert.Equal(["http://127.0.0.1/*"], await AskedForAsync(page));
        Assert.Equal(Address, await KeptAsync());
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task US4_S2_It_says_that_nobody_is_signed_in_and_leads_there(string engine)
    {
        _ = engine;
        App.WithFormsSignIn();
        await StartBrowserAsync(null);
        var page = await OpenSetUpAsync();

        await EnterAsync(page, Address);

        await Expect(Answer(page)).ToHaveTextAsync("Winnow answers. You are not signed in there yet.");
        var signIn = await Browser.RunAndWaitForPageAsync(() => page.GetByRole(AriaRole.Link, new() { Name = "Open Winnow to sign in" }).ClickAsync());
        await SignInAsync(signIn);
        await Expect(signIn).ToHaveURLAsync(Address + "/");
        await page.BringToFrontAsync();
        await EnterAsync(page, Address);
        await Expect(Answer(page)).ToHaveTextAsync(Ready);
        await Expect(page.GetByRole(AriaRole.Link)).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine("not an address", "That is not an address.", Only = Browsers.Chromium)]
    [EveryEngine(Nobody, "Nothing answers at http://localhost:9.", Only = Browsers.Chromium)]
    public async Task US4_S3_An_address_without_an_answer_is_not_kept_and_can_be_corrected(string engine, string entered, string words)
    {
        _ = engine;
        await StartBrowserAsync(null);
        var page = await OpenSetUpAsync();

        await EnterAsync(page, entered);

        await Expect(Answer(page)).ToHaveTextAsync(words);
        await Expect(Entered(page)).ToHaveAttributeAsync("aria-invalid", "true");
        await Expect(Entered(page)).ToHaveValueAsync(entered);
        Assert.Equal(await AskedForAsync(page), await GivenBackAsync(page));
        Assert.Equal(string.Empty, await KeptAsync());
        await EnterAsync(page, Address);
        await Expect(Answer(page)).ToHaveTextAsync(Ready);
        await Expect(Entered(page)).ToHaveAttributeAsync("aria-invalid", "false");
    }

    /// <summary>On a slow computer the page may know the address that it kept only after the owner has begun to type.</summary>
    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task What_is_typed_already_is_not_replaced_by_the_address_that_was_kept(string engine)
    {
        _ = engine;
        await StartBrowserAsync(null);
        await Browser.AddInitScriptAsync(
            """
            if (location.pathname === '/setup.html') {
              const get = chrome.storage.local.get.bind(chrome.storage.local)
              chrome.storage.local.get = (...what) => new Promise((done) => { window.letGo = () => done(get(...what)) })
            }
            """);
        var page = await OpenSetUpAsync();
        await Entered(page).FillAsync("https://winnow.example.com");
        await Entered(page).BlurAsync();

        await page.EvaluateAsync("letGo()");

        await Expect(Entered(page)).ToBeFocusedAsync(); // the last thing that the page does when it opens
        await Expect(Entered(page)).ToHaveValueAsync("https://winnow.example.com");
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task US4_S3_Something_else_at_the_address_is_named_and_kept(string engine)
    {
        _ = engine;
        _other.Answers = app => app.MapFallback(() => Results.Content("<!doctype html><title>Who are you?</title>", "text/html"));
        await _other.StartAsync();
        await StartBrowserAsync(null);
        var page = await OpenSetUpAsync();

        await EnterAsync(page, _other.Address);

        await Expect(Answer(page)).ToHaveTextAsync("Something answers there, but it is not Winnow. If a sign-in stands in front of it, sign in there first.");
        Assert.Equal(_other.Address.TrimEnd('/'), await KeptAsync());
        await Expect(page.GetByRole(AriaRole.Link)).ToHaveAttributeAsync("href", _other.Address.TrimEnd('/'));
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task Without_the_permission_of_the_browser_nothing_is_kept_or_asked(string engine)
    {
        _ = engine;
        await StartBrowserAsync(null);
        var page = await OpenSetUpAsync(agrees: false);

        await EnterAsync(page, Address);

        await Expect(Answer(page)).ToHaveTextAsync("Without the permission of the browser the button cannot reach Winnow.");
        Assert.Equal(string.Empty, await KeptAsync());
        Assert.Equal(0, Asked);
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task US4_S4_With_a_new_address_the_old_one_is_given_back(string engine)
    {
        _ = engine;
        _other.Answers = app => app.MapGet("/api/v1/session", () => Results.Json(new { signedIn = false, csrfToken = (string?)null }));
        await _other.StartAsync();
        await StartBrowserAsync(null);
        await LookForWinnowAtAsync(Address);
        var page = await OpenSetUpAsync();
        await Expect(Entered(page)).ToHaveValueAsync(Address);

        await EnterAsync(page, _other.Address);

        await Expect(Answer(page)).ToHaveTextAsync(Ready);
        Assert.Equal(_other.Address.TrimEnd('/'), await KeptAsync());
        Assert.Equal(["http://127.0.0.1/*"], await GivenBackAsync(page));
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task Another_port_of_the_same_host_keeps_the_permission(string engine)
    {
        _ = engine;
        await StartBrowserAsync("http://127.0.0.1:9");
        await VisitAsync(OtherPage);
        var window = await ChooseAsync(Link);
        await ExpectAsync(window, "Not added. Winnow cannot be reached at http://127.0.0.1:9.", "Try again", "Change the address");
        await Expect(Entered(await OpenFromAsync(window, "Change the address"))).ToHaveValueAsync("http://127.0.0.1:9");
        var page = await OpenSetUpAsync();

        await EnterAsync(page, Address);

        await Expect(Answer(page)).ToHaveTextAsync(Ready);
        Assert.Equal(Address, await KeptAsync());
        Assert.Empty(await GivenBackAsync(page));
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task A_new_address_that_does_not_answer_leaves_the_old_one(string engine)
    {
        _ = engine;
        await StartBrowserAsync(null);
        await LookForWinnowAtAsync(Address);
        var page = await OpenSetUpAsync();

        await EnterAsync(page, Nobody);

        await Expect(Answer(page)).ToHaveTextAsync("Nothing answers at http://localhost:9.");
        Assert.Equal(Address, await KeptAsync());
        Assert.Equal(["http://localhost/*"], await GivenBackAsync(page));
    }

    [Theory]
    [EveryEngine(Only = Browsers.Chromium)]
    public async Task US4_S6_A_newer_one_in_another_folder_still_knows_the_address(string engine)
    {
        _ = engine;
        await StartBrowserAsync(null);
        await EnterAsync(await OpenSetUpAsync(), Address);
        await UntilAsync(async () => await KeptAsync() == Address, "the address was kept");

        await RestartFromOtherFolderAsync(from: Nobody);

        await Expect(Entered(await OpenSetUpAsync())).ToHaveValueAsync(Address);
        await VisitAsync(OtherPage);
        await ExpectAsync(await ChooseAsync(Link), "Added to Winnow.", "Open");
    }
}
