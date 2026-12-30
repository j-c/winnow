using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Adding;

/// <summary>
/// FR-023, SC-005: a website that is not Winnow leads the owner's browser to <c>/add</c> in every way that a page can. Nothing is added
/// without a press by the owner, whatever protects Winnow, and also not when they sign in on the way.
/// </summary>
public sealed class ForeignPageTests : AddingTest, IAsyncLifetime
{
    private const string LinkTo = "a link";
    private const string NewWindow = "a new window";
    private const string Script = "a script";
    private const string FormToAddress = "a form that makes an address";
    private const string Form = "a form that is sent";

    private readonly ForeignSite _foreign = new();

    public async ValueTask InitializeAsync() => await _foreign.StartAsync();

    public override async ValueTask DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            await _foreign.DisposeAsync();
        }
    }

    private string AddAddress => $"{Address}/add?url={Uri.EscapeDataString($"https://youtu.be/{Video}")}";

    /// <summary>A page of the foreign website.</summary>
    private async Task<IPage> VisitAsync(IBrowserContext context)
    {
        await context.RouteAsync(_foreign.Address + "**", route => route.ContinueAsync());
        var page = await context.NewPageAsync();
        await page.GotoAsync(_foreign.Address);
        return page;
    }

    /// <summary>Goes to Winnow in one of these ways, and gives the page that Winnow is shown in.</summary>
    private async Task<IPage> LeadAsync(IPage foreign, string way)
    {
        const string Send =
            """
            ([method, address, link]) => {
              const form = Object.assign(document.createElement('form'), { method, action: address })
              form.append(Object.assign(document.createElement('input'), { name: 'text', value: link }))
              document.body.append(form)
              setTimeout(() => form.submit())
            }
            """;
        switch (way)
        {
            case LinkTo:
                await foreign.EvaluateAsync("address => document.body.append(Object.assign(document.createElement('a'), { href: address, textContent: 'Go' }))", AddAddress);
                await foreign.GetByText("Go").ClickAsync();
                return foreign;
            case NewWindow:
                return await foreign.RunAndWaitForPopupAsync(() => foreign.EvaluateAsync("address => { window.open(address) }", AddAddress));
            case Script:
                await foreign.EvaluateAsync("address => { setTimeout(() => location.assign(address)) }", AddAddress);
                return foreign;
            case FormToAddress:
                await foreign.EvaluateAsync(Send, new[] { "get", Address + "/add", Link });
                return foreign;
            default:
                await foreign.EvaluateAsync(Send, new[] { "post", Address + "/add", Link });
                return foreign;
        }
    }

    private async Task AssertOnlyAskedAsync(IPage page)
    {
        await Expect(Said(page)).ToHaveTextAsync(WhoSentIt);
        await Expect(Field(page)).ToHaveValueAsync(Link);
        await ExpectLibraryAsync(page);
        Assert.Empty(await VideosAsync());
        Assert.Equal(["cross-site"], App.Origins); // or else this would not be the test that it should be

        await Button(page, "Get gist").ClickAsync();
        await Expect(Rows(page)).ToHaveCountAsync(1);
        Assert.Equal([Video], await VideosAsync());
    }

    [Theory]
    [EveryEngine(LinkTo)]
    [EveryEngine(NewWindow)]
    [EveryEngine(Script)]
    [EveryEngine(FormToAddress)]
    [EveryEngine(Form)]
    public async Task Without_protection_Winnow_asks(string engine, string way)
    {
        var context = await NewContextAsync(engine, Screens.Named(Screens.Laptop).Options(engine));

        var page = await LeadAsync(await VisitAsync(context), way);

        await AssertOnlyAskedAsync(page);
    }

    [Theory]
    [EveryEngine(LinkTo)]
    [EveryEngine(NewWindow)]
    [EveryEngine(Form)]
    public async Task Signed_in_Winnow_asks(string engine, string way)
    {
        App.WithFormsSignIn();
        var context = await NewContextAsync(engine, Screens.Named(Screens.Laptop).Options(engine));
        var own = await context.NewPageAsync();
        await own.GotoAsync("/");
        await SignInAsync(own);
        await Expect(own.GetByRole(AriaRole.Banner)).ToBeVisibleAsync();
        await own.CloseAsync();

        var page = await LeadAsync(await VisitAsync(context), way);

        await AssertOnlyAskedAsync(page);
    }

    [Theory]
    [EveryEngine(LinkTo)]
    [EveryEngine(NewWindow)]
    [EveryEngine(Form)]
    public async Task US3_S5_Signed_out_Winnow_asks_after_the_sign_in(string engine, string way)
    {
        App.WithFormsSignIn();
        var context = await NewContextAsync(engine, Screens.Named(Screens.Laptop).Options(engine));

        var page = await LeadAsync(await VisitAsync(context), way);
        await ExpectSignInAsync(page);
        await SignInAsync(page);

        await AssertOnlyAskedAsync(page);
    }

    /// <summary>Here the browser says after the sign-in that the request came from Winnow itself (research R2).</summary>
    [Theory]
    [EveryEngine]
    public async Task A_sign_in_that_a_website_chose_the_next_address_for_adds_nothing(string engine)
    {
        App.WithFormsSignIn();
        var context = await NewContextAsync(engine, Screens.Named(Screens.Laptop).Options(engine));
        var page = await VisitAsync(context);
        var next = Uri.EscapeDataString(AddAddress[Address.Length..]);

        await page.EvaluateAsync("address => { setTimeout(() => location.assign(address)) }", $"{Address}/login?returnUrl={next}");
        await ExpectSignInAsync(page);
        await SignInAsync(page);

        await Expect(Said(page)).ToHaveTextAsync(WhoSentIt);
        Assert.Empty(await VideosAsync());
        Assert.Equal(["same-origin"], App.Origins);
    }

    /// <summary>Ways that show nothing of Winnow: in a frame, as a picture, loaded ahead of time, and with a request of a script.</summary>
    [Theory]
    [EveryEngine]
    public async Task What_is_not_seen_adds_nothing(string engine)
    {
        Expected.AddRange(["frame-ancestors", "X-Frame-Options", "/add?url=", "/?ask=", "Load denied"]);
        var context = await NewContextAsync(engine, Screens.Named(Screens.Laptop).Options(engine));
        _foreign.Html =
            $$"""
            <title>Foreign</title>
            <iframe src="{{AddAddress}}&from=frame"></iframe>
            <img src="{{AddAddress}}&from=picture" alt="">
            <link rel="prefetch" href="{{AddAddress}}&from=ahead">
            <iframe name="hidden"></iframe>
            <form method="post" action="{{Address}}/add" target="hidden"><input name="text" value="{{Link}}"></form>
            <script>
              document.forms[0].submit()
              fetch('{{AddAddress}}&from=script', { mode: 'no-cors', credentials: 'include' }).catch(() => {})
            </script>
            """;

        var page = await VisitAsync(context);
        await UntilAsync(() => Task.FromResult(App.Origins.Count >= 4), () => $"four requests had come, instead of {App.Origins.Count}");
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        Assert.Empty(await VideosAsync());
        Assert.All(App.Origins, origin => Assert.Equal("cross-site", origin));
    }
}
