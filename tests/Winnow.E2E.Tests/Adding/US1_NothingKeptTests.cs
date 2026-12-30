using Microsoft.Playwright;
using Winnow.E2E.Tests.Interface;

namespace Winnow.E2E.Tests.Adding;

/// <summary>The background script that is there for Chrome on Android changes nothing (008 FR-010, FR-011, research R4).</summary>
public sealed class US1_NothingKeptTests : AddingTest
{
    private readonly Line _line = new();

    protected override string Through(string address) => _line.To(address).Address;

    public override async ValueTask DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            _line.Dispose();
        }
    }

    /// <summary>
    /// The background script of the page once it runs, and how much there is wherever a page can keep something. The router has
    /// always had a record of its own in the storage of the tab, for scroll positions.
    /// </summary>
    private static Task<string> KeptAsync(IPage page) => page.EvaluateAsync<string>(
        """
        async () => {
          const { active } = await navigator.serviceWorker.ready
          const databases = indexedDB.databases ? await indexedDB.databases() : []
          return [new URL(active.scriptURL).pathname, (await caches.keys()).length, databases.length, localStorage.length].join(' ')
        }
        """);

    /// <summary>
    /// A browser with the background script, which the other tests do without. WebKit asks the internet itself while a script is in charge,
    /// whatever <see cref="InterfaceTest"/> has for it, so here no picture is asked for.
    /// </summary>
    private async Task<IBrowserContext> WithScriptAsync(string engine)
    {
        var options = Screens.Named(Screens.Phone).Options(engine);
        options.ServiceWorkers = ServiceWorkerPolicy.Allow;
        var context = await NewContextAsync(engine, options);
        await context.AddInitScriptAsync("Object.defineProperty(HTMLImageElement.prototype, 'src', { set() {} })");
        return context;
    }

    [Theory]
    [EveryEngine]
    public async Task The_background_script_answers_nothing_and_keeps_nothing(string engine)
    {
        var page = await OpenAsync(await WithScriptAsync(engine), "/");
        var kept = await KeptAsync(page);

        List<string> answered = [];
        page.Response += (_, response) =>
        {
            if (response.FromServiceWorker)
            {
                answered.Add(response.Url);
            }
        };
        await page.ReloadAsync(); // now the script is in charge of the page
        await AddAsync(page, Link);
        await Expect(Rows(page)).ToHaveCountAsync(1);

        Assert.Equal("/sw.js 0 0 0", kept);
        Assert.Equal(kept, await KeptAsync(page));
        Assert.Empty(answered);
        var asked = await page.EvaluateAsync<string[]>("performance.getEntriesByType('resource').map(r => new URL(r.name).origin)");
        Assert.All(asked, origin => Assert.Equal(Address, origin));
    }

    [Theory]
    [EveryEngine("delete Navigator.prototype.serviceWorker")]
    [EveryEngine("if (navigator.serviceWorker) navigator.serviceWorker.register = () => Promise.reject(new Error('Not here.'))")]
    public async Task Where_there_can_be_none_nothing_is_said(string engine, string script)
    {
        var context = await WithScriptAsync(engine);
        await context.AddInitScriptAsync(script);
        var page = await OpenAsync(context, "/");

        await AddAsync(page, Link);

        await Expect(Rows(page)).ToHaveCountAsync(1);
        await Expect(page.GetByRole(AriaRole.Alert)).ToHaveCountAsync(0); // and an error in a script would fail the test
    }

    [Theory]
    [EveryEngine]
    public async Task US1_S6_Without_a_connection_the_browser_says_so_and_nothing_is_kept_or_added_later(string engine)
    {
        Expected.AddRange(["Failed to load resource", "access control checks", "NetworkError", "can’t establish a connection", "was interrupted", "Load failed", "Failed to fetch"]);
        var page = await OpenAsync(await WithScriptAsync(engine), "/");
        await KeptAsync(page);
        _line.Cut();

        string? failed = null;
        page.RequestFailed += (_, request) => failed = request.IsNavigationRequest ? request.Url : failed;
        await ShareAsync(page, $"https://youtu.be/{Video}");
        await UntilAsync(() => Task.FromResult(failed is not null), "sharing had failed");
        Assert.EndsWith("/add", failed);
        if (engine != Browsers.WebKit) // Playwright's WebKit stays on the page. Phones that can share to Winnow have Chrome
        {
            await Expect(page.GetByRole(AriaRole.Banner)).ToHaveCountAsync(0); // it is the browser's page, and not one of Winnow's
        }

        _line.Mend();
        var later = await OpenAsync(page.Context, "/");
        await Expect(later.GetByText("Nothing here yet.")).ToBeVisibleAsync();
        Assert.Equal("/sw.js 0 0 0", await KeptAsync(later));
        Assert.Empty(await VideosAsync());

        await ShareAsync(later, $"https://youtu.be/{Video}");
        await Expect(Rows(later)).ToHaveCountAsync(1);
    }
}
