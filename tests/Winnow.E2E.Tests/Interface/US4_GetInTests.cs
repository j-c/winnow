using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>US4: the three ways a copy can be protected, from the address of a gist to signing out (FR-029, FR-030).</summary>
public sealed class US4_GetInTests : InterfaceTest, IAsyncLifetime
{
    private readonly FakeOidcProvider _provider = new();
    private readonly Line _line = new();

    protected override string Through(string address) => _line.To(address).Address;

    public async ValueTask InitializeAsync() => await _provider.StartAsync();

    public override async ValueTask DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            _line.Dispose();
            await _provider.DisposeAsync();
        }
    }

    private static ILocator SignOut(IPage page) => Button(page.GetByRole(AriaRole.Banner), "Sign out");

    private static ILocator Heading(IPage page) => page.GetByRole(AriaRole.Heading, new() { Level = 1 });

    private static async Task SignInAsync(IPage page, string username = FormsCopy.Username, string password = FormsCopy.Password)
    {
        await page.GetByLabel("Username").FillAsync(username);
        await page.GetByLabel("Password").FillAsync(password);
        await Button(page, "Sign in").ClickAsync();
    }

    /// <summary>Opens the address of a gist without a session. Everything that the browser gets is looked at.</summary>
    private async Task<(IPage Page, string Address)> VisitAsync(string engine, string screen = Screens.Laptop)
    {
        StartApp();
        var id = await App.SeedGistAsync("aaaaaaaaaaa", "A private title", additions: [], cancellationToken: Ct);
        var context = await NewContextAsync(engine, Screens.Named(screen).Options(engine));
        await context.RouteAsync(_provider.Authority + "/**", route => route.ContinueAsync());
        var page = await context.NewPageAsync();
        await page.GotoAsync($"/items/{id}");
        return (page, $"{Address}/items/{id}");
    }

    [Theory]
    [EveryEngine]
    public async Task US4_S1_Without_protection_one_is_in_and_nothing_offers_to_sign_in_or_out(string engine)
    {
        var (page, address) = await VisitAsync(engine);

        await Expect(page).ToHaveURLAsync(address);
        await Expect(Heading(page).First).ToHaveTextAsync("A private title");
        await Expect(page.Locator(".transcript li")).ToHaveCountAsync(60); // everything is there by now
        await Expect(page.GetByRole(AriaRole.Banner).GetByText(new Regex("sign", RegexOptions.IgnoreCase))).ToHaveCountAsync(0);
    }

    [Theory]
    [EveryEngine(Screens.Phone)]
    [EveryEngine(Screens.Laptop)]
    public async Task US4_S2_With_a_username_and_password_the_form_leads_to_the_gist(string engine, string screen)
    {
        Expected.Add("429");
        App.WithFormsSignIn();
        var (page, address) = await VisitAsync(engine, screen);
        await Expect(page).ToHaveURLAsync(new Regex("/login\\?returnUrl="));
        await Expect(Heading(page)).ToHaveTextAsync("Sign in");
        await Expect(page).ToHaveTitleAsync("W · Sign in");
        await AssertNoSidewaysScrollingAsync(page);

        await SignInAsync(page, username: "somebody");
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Incorrect username or password.");
        await SignInAsync(page, password: "wrong");
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Incorrect username or password.");
        await SignInAsync(page);
        await Expect(page).ToHaveURLAsync(address);
        await Expect(Heading(page).First).ToHaveTextAsync("A private title");
        await Expect(SignOut(page)).ToBeVisibleAsync();

        // Too often. The page is left first: whatever it still asks for without a session would lead to the sign-in by itself.
        await page.GotoAsync("about:blank");
        await page.Context.ClearCookiesAsync();
        await page.GotoAsync("/login");
        for (var attempt = 4; attempt <= 6; attempt++)
        {
            await SignInAsync(page, password: "wrong");
            await Expect(page.GetByRole(AriaRole.Alert)).ToBeVisibleAsync();
        }

        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveTextAsync("Too many attempts. Wait 15 minutes, then try again.");
        await AssertNoSidewaysScrollingAsync(page);
    }

    [Theory]
    [EveryEngine(false)]
    [EveryEngine(true)]
    public async Task US4_S3_S5_A_provider_leads_to_the_gist_and_signing_out_ends_the_session(string engine, bool providerEndsItsOwn)
    {
        _provider.AdvertiseEndSession = providerEndsItsOwn;
        App.WithProvider(_provider, _line.Address);
        var (page, address) = await VisitAsync(engine);

        await Expect(page).ToHaveURLAsync(address);
        await Expect(Heading(page).First).ToHaveTextAsync("A private title");
        await SignOut(page).ClickAsync();

        await Expect(page).ToHaveURLAsync(Address + "/signed-out");
        await Expect(Heading(page)).ToHaveTextAsync("Signed out");
        Assert.DoesNotContain(await page.Context.CookiesAsync([Address]), c => c.Name == "winnow.session");
    }

    [Theory]
    [EveryEngine(true, "Access denied", "this account is not allowed")]
    [EveryEngine(false, "Sign-in problem", "the identity provider was unreachable or refused")]
    public async Task US4_S4_A_page_says_whether_the_account_is_not_allowed_or_the_sign_in_failed(string engine, bool isOther, string heading, string why)
    {
        Expected.AddRange(["403", "502"]);
        if (isOther)
        {
            _provider.Claims["sub"] = "somebody-else";
        }

        App.WithProvider(_provider, _line.Address);
        if (!isOther)
        {
            App.WithSetting("Auth:Oidc:ClientSecret", "not-the-secret");
        }

        var (page, _) = await VisitAsync(engine);

        await Expect(Heading(page)).ToHaveTextAsync(heading);
        await Expect(page.GetByRole(AriaRole.Main)).ToContainTextAsync(why);
        await Expect(page.GetByRole(AriaRole.Main).GetByRole(AriaRole.Link)).ToHaveAttributeAsync("href", "/login");
        Assert.DoesNotContain(await page.Context.CookiesAsync([Address]), c => c.Name == "winnow.session");
    }

    [Theory]
    [EveryEngine]
    public async Task US4_S5_After_signing_out_Back_shows_no_gist(string engine)
    {
        App.WithFormsSignIn();
        var (page, address) = await VisitAsync(engine);
        await SignInAsync(page);
        await Expect(page).ToHaveURLAsync(address);
        await Expect(Rows(page)).ToHaveCountAsync(1);

        await SignOut(page).ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/signed-out");
        await Expect(Heading(page)).ToHaveTextAsync("Signed out");

        await page.EvaluateAsync("history.back()");
        await Expect(Heading(page)).ToHaveTextAsync("Sign in");
        Assert.DoesNotContain("A private title", await page.ContentAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [EveryEngine]
    public async Task Signing_out_with_words_that_are_not_saved_asks_first(string engine)
    {
        App.WithFormsSignIn();
        var (page, _) = await VisitAsync(engine);
        await SignInAsync(page);
        await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Settings" }).ClickAsync();
        await Description(page).FillAsync("Half a thought");

        await SignOut(page).ClickAsync();
        await Button(LeaveQuestion(page), "Stay").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/settings/system");
        await Expect(Description(page)).ToHaveValueAsync("Half a thought");

        await SignOut(page).ClickAsync();
        await Button(LeaveQuestion(page), "Leave without saving").ClickAsync();
        await Expect(page).ToHaveURLAsync(Address + "/signed-out");
    }

    [Theory]
    [EveryEngine]
    public async Task US4_S6_Without_a_session_nothing_of_the_library_reaches_the_browser(string engine)
    {
        Expected.AddRange(["401", "404", "Failed to load"]);
        App.WithFormsSignIn();
        StartApp();
        var id = await App.SeedGistAsync("aaaaaaaaaaa", "A private title", additions: [], cancellationToken: Ct);
        var context = await NewContextAsync(engine, Screens.Named(Screens.Laptop).Options(engine));
        var page = await context.NewPageAsync();
        List<Task<string>> received = [];
        page.Response += (_, response) => received.Add(ReadAsync(response));

        foreach (var address in new[] { "/", $"/items/{id}", "/settings", "/settings/system", "/settings/ratings", "/taste/ratings", "/taste/check", "/nothing/here", "/api/v1/items", $"/api/v1/items/{id}", $"/api/v1/items/{id}/transcript", "/api/v1/events", "/api/v1/taste/export", "/openapi/v1.json" })
        {
            if (address.StartsWith("/api/", StringComparison.Ordinal))
            {
                await page.EvaluateAsync("address => fetch(address).then(answer => answer.text())", address); // no browser shows these as a page of its own
            }
            else
            {
                await page.GotoAsync(address);
            }
        }

        Assert.True(received.Count >= 11, "The answers were not seen.");
        foreach (var text in await Task.WhenAll(received.ToArray()))
        {
            Assert.DoesNotContain("private", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("aaaaaaaaaaa", text, StringComparison.Ordinal);
        }

        static async Task<string> ReadAsync(IResponse response)
        {
            try
            {
                return response.Status is >= 300 and < 400 ? string.Empty : await response.TextAsync();
            }
            catch (PlaywrightException)
            {
                return string.Empty; // the page went on before it was read
            }
        }
    }
}
