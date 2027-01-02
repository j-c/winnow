using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Winnow.Core.Abstractions;
using Winnow.Core.Gists;
using Winnow.Core.Items;
using Winnow.Core.Transcripts;
using Winnow.E2E.Tests.Player;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Interface;

/// <summary>
/// A test of the built interface against the real app with its fakes. Everything that a page reports as wrong fails the test: errors in
/// scripts, a breach of the security policy, and requests to other servers.
/// </summary>
public abstract class InterfaceTest : IAsyncDisposable
{
    /// <summary>How long a change may take to show on the screen (SC-006), and a known video to open (SC-005).</summary>
    protected const float Soon = 2_000;

    private readonly ConcurrentQueue<string> _faults = new();
    private readonly List<IBrowserContext> _contexts = [];
    private PlaywrightHost? _host;
    private HttpClient? _api;

    protected WinnowAppFactory App { get; } = new WinnowAppFactory().WithBuiltInterface();

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Faults that the test causes on purpose, by a part of their text.</summary>
    protected List<string> Expected { get; } = [];

    /// <summary>
    /// Takes the place of YouTube's player in a test that wants to play something. In every other test a request to that player is a fault,
    /// because nothing of it may be loaded before the owner starts a video (006 SC-005).
    /// </summary>
    protected StandIn? Player { get; init; }

    protected string Address { get; private set; } = string.Empty;

    /// <summary>Talks to the app beside the browser, as another device would.</summary>
    protected HttpClient Api
    {
        get
        {
            StartApp();
            return _api ??= new HttpClient { BaseAddress = new Uri(App.ServerAddress) };
        }
    }

    /// <summary>The address that the browser uses, for a test that puts something in between.</summary>
    protected virtual string Through(string address) => address;

    /// <summary>Starts the server; settings and seeds that have to be there from the start come before.</summary>
    protected void StartApp()
    {
        if (Address.Length == 0)
        {
            App.UseKestrel(0);
            App.StartServer();
            Address = Through(App.ServerAddress);
        }
    }

    protected Task<IPage> OpenAsync(string engine, string screen, string path = "/") => OpenAsync(engine, Screens.Named(screen), path);

    protected async Task<IPage> OpenAsync(string engine, Screen screen, string path = "/", ColorScheme scheme = ColorScheme.Light, ReducedMotion motion = ReducedMotion.NoPreference)
    {
        var options = screen.Options(engine, scheme);
        options.ReducedMotion = motion;
        var context = await NewContextAsync(engine, options);
        return await OpenAsync(context, path);
    }

    protected async Task<IBrowserContext> NewContextAsync(string engine, BrowserNewContextOptions options)
    {
        Assert.SkipUnless(WinnowAppFactory.InterfaceIsBuilt, "The interface is not built. Run scripts/build-ui.sh.");
        StartApp();
        _host ??= await PlaywrightHost.BorrowAsync(engine);
        options.BaseURL = Address;
        options.ServiceWorkers ??= ServiceWorkerPolicy.Block; // once Winnow's is in charge of a page, WebKit takes no notice of any RouteAsync
        var context = await _host.Browser.NewContextAsync(options);
        _contexts.Add(context);
        context.SetDefaultTimeout(15_000);
        await context.RouteAsync(url => !url.StartsWith(Address, StringComparison.Ordinal), route =>
        {
            // No test needs the internet: pictures from YouTube are one grey dot, and pages of others are empty.
            var url = new Uri(route.Request.Url);
            if (url.Host.EndsWith(".ytimg.com", StringComparison.Ordinal))
            {
                return route.FulfillAsync(new RouteFulfillOptions { ContentType = "image/svg+xml", Body = Picture });
            }

            var isPlayer = route.Request.Url.StartsWith(StandIn.Server, StringComparison.Ordinal);
            if (isPlayer && Player is not null && url.AbsolutePath.StartsWith("/embed/", StringComparison.Ordinal))
            {
                return Player.AnswerAsync(route);
            }

            if (route.Request.IsNavigationRequest && !isPlayer)
            {
                return route.FulfillAsync(new RouteFulfillOptions { ContentType = "text/html", Body = "<title>Elsewhere</title>" });
            }

            _faults.Enqueue("asked another server: " + route.Request.Url);
            return route.AbortAsync();
        });
        context.Console += (_, message) =>
        {
            if (message.Type == "error" && !IsGreeting(message.Text))
            {
                _faults.Enqueue("console: " + message.Text);
            }
        };
        context.WebError += (_, error) =>
        {
            // This one is a notice: rows got their real height while a browser was telling about sizes, and it goes on in the next frame.
            var isNotice = error.Error.Contains("ResizeObserver loop", StringComparison.Ordinal) || IsCutOff(error.Error);
            if (!isNotice)
            {
                _faults.Enqueue("script: " + error.Error);
            }
        };
        await context.AddInitScriptAsync("addEventListener('securitypolicyviolation', e => console.error('policy: ' + e.violatedDirective + ' ' + e.blockedURI))");
        return context;
    }

    /// <summary>
    /// WebKit calls it a lack of access when leaving a page cuts off a request, also one to Winnow itself, where access is never checked.
    /// Playwright takes what comes before the first colon for a name, and so loses a slash of the address.
    /// </summary>
    private bool IsCutOff(string error) => Regex.IsMatch(
        error, $@"^(Fetch API|EventSource) cannot load http:(//| /){Regex.Escape(new Uri(Address).Authority)}/\S* due to access control checks\.");

    /// <summary>The first words to the player come while its frame is still empty, and WebKit, and Firefox when it is slow, call that an error.</summary>
    private bool IsGreeting(string error) => Player is not null
        && (error.StartsWith($"Unable to post message to {StandIn.Server}", StringComparison.Ordinal)
            || error.Contains($"The target origin provided (‘{StandIn.Server}’) does not match the recipient window’s origin (‘{Address.TrimEnd('/')}’)", StringComparison.Ordinal));

    protected static async Task<IPage> OpenAsync(IBrowserContext context, string path)
    {
        var page = await context.NewPageAsync();
        await page.GotoAsync(path);
        await Assertions.Expect(page.GetByRole(AriaRole.Banner)).ToBeVisibleAsync();
        return page;
    }

    protected static ILocatorAssertions Expect(ILocator locator) => Assertions.Expect(locator);

    protected static IPageAssertions Expect(IPage page) => Assertions.Expect(page);

    /// <summary>The rows of the library, newest first.</summary>
    protected static ILocator Rows(IPage page) => page.Locator(".list-column .row");

    /// <summary>What belongs to the open gist, without its transcript.</summary>
    protected static ILocator Gist(IPage page) => page.Locator(".gist-column");

    /// <summary>
    /// The line of the transcript that an address or a key point leads to, once it is there. It is waited for by counting: at every look at
    /// which another expectation is not met yet, Playwright writes down the whole page, and with a long transcript Chromium then stands still
    /// for seconds.
    /// </summary>
    protected static async Task<ILocator> CurrentLineAsync(IPage page)
    {
        var line = page.Locator(".transcript li[aria-current=location]");
        await Expect(line).ToHaveCountAsync(1);
        return line;
    }

    protected static ILocator Button(ILocator within, string name) => within.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    protected static ILocator Button(IPage page, string name) => page.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    protected static Task AddAsync(IPage page, string link) => AddAsync(page.Locator("body"), link);

    protected static async Task AddAsync(ILocator within, string link)
    {
        var field = within.GetByLabel("Paste a YouTube link");
        await field.FillAsync(link);
        await field.PressAsync("Enter");
    }

    /// <summary>Marks the page, so that <see cref="AssertNotReloadedAsync"/> sees whether it was loaded again.</summary>
    protected static Task<int> ScrolledAsync(ILocator column) => column.EvaluateAsync<int>("e => Math.round(e.scrollTop)");

    /// <summary>
    /// Clicks, and says how far the column was scrolled when the pointer went down. Playwright scrolls by itself before a click when what it
    /// should click still moved a moment ago, so a position from before that says nothing about Winnow.
    /// </summary>
    protected static async Task<int> ClickInAsync(ILocator column, ILocator target)
    {
        await column.EvaluateAsync(
            "e => document.addEventListener('pointerdown', () => { window.scrolledAtClick = Math.round(e.scrollTop) }, { capture: true, once: true })");
        await target.ClickAsync();
        return await column.EvaluateAsync<int>("() => window.scrolledAtClick");
    }

    protected static Task MarkPageAsync(IPage page) => page.EvaluateAsync("window.notReloaded = true");

    protected static async Task AssertNotReloadedAsync(IPage page) => Assert.True(await page.EvaluateAsync<bool>("window.notReloaded === true"), "The page was loaded again.");

    protected static async Task AssertNoSidewaysScrollingAsync(IPage page) =>
        Assert.Equal(0, await page.EvaluateAsync<int>("Math.max(0, document.documentElement.scrollWidth - document.documentElement.clientWidth)"));

    /// <summary>How far the page itself can be scrolled. Beside columns, which scroll by themselves, that is not at all.</summary>
    protected const string ScrollsBehind = "document.scrollingElement.scrollHeight - document.scrollingElement.clientHeight";

    /// <summary>The field on the settings for what is worth the owner's time. What is typed there is saved with its button.</summary>
    protected static ILocator Description(IPage page) => page.GetByLabel("What is worth your time?");

    /// <summary>The button of the open gist that shows and hides the reason and the choice of a verdict.</summary>
    protected static ILocator SuggestionButton(IPage page) => Gist(page).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^(Why, or change the|Choose a) verdict$") });

    /// <summary>Shows them, unless they are shown already.</summary>
    protected static async Task OpenSuggestionAsync(IPage page)
    {
        if (await SuggestionButton(page).GetAttributeAsync("aria-expanded") == "false")
        {
            await SuggestionButton(page).ClickAsync();
        }

        await Expect(SuggestionButton(page)).ToHaveAttributeAsync("aria-expanded", "true");
    }

    /// <summary>The three dots at the top of a gist, which open its menu.</summary>
    protected static ILocator Dots(IPage page) => Button(Gist(page), "More actions");

    /// <summary>An entry of that menu, which is there only while it is open.</summary>
    protected static ILocator Choice(IPage page, string name) => Gist(page).GetByRole(AriaRole.Menuitem, new() { Name = name, Exact = true });

    /// <summary>Opens the menu and chooses, once that can be chosen.</summary>
    protected static async Task ChooseAsync(IPage page, string name)
    {
        await Dots(page).ClickAsync();
        await Expect(Choice(page, name)).ToHaveAttributeAsync("aria-disabled", "false");
        await Choice(page, name).ClickAsync();
    }

    /// <summary>Whether an entry can be chosen. Opens the menu for it, and closes it again.</summary>
    protected static async Task CanBeChosenAsync(IPage page, string name, bool can)
    {
        await Dots(page).ClickAsync();
        await Expect(Choice(page, name)).ToHaveAttributeAsync("aria-disabled", can ? "false" : "true");
        await page.Keyboard.PressAsync("Escape");
        await Expect(Choice(page, name)).ToHaveCountAsync(0);
    }

    /// <summary>The button of the transcript on a phone, where it is closed at first.</summary>
    protected static ILocator TranscriptFold(IPage page) => Gist(page).GetByRole(AriaRole.Button, new() { NameRegex = new Regex("^Transcript") });

    /// <summary>Opens it and waits for its lines. They move what stands under them, and a press that begins before that would be lost.</summary>
    protected static async Task OpenTranscriptAsync(IPage page)
    {
        await TranscriptFold(page).ClickAsync();
        await Expect(TranscriptFold(page)).ToHaveAttributeAsync("aria-expanded", "true");
        await Expect(page.Locator(".transcript li")).Not.ToHaveCountAsync(0);
    }

    /// <summary>The panel near the end of a gist with how it was made, which is closed at first.</summary>
    protected static ILocator About(IPage page) => Gist(page).Locator(".about");

    /// <summary>Opens that panel, unless it is open already.</summary>
    protected static async Task OpenAboutAsync(IPage page)
    {
        var button = Button(About(page), "About this gist");
        if (await button.GetAttributeAsync("aria-expanded") == "false")
        {
            await button.ClickAsync();
        }

        await Expect(button).ToHaveAttributeAsync("aria-expanded", "true");
    }

    protected internal static async Task SignInAsync(IPage page)
    {
        await page.GetByLabel("Username").FillAsync(FormsCopy.Username);
        await page.GetByLabel("Password").FillAsync(FormsCopy.Password);
        await Button(page, "Sign in").ClickAsync();
    }

    /// <summary>
    /// From the bar to a group of the settings, the way the owner goes there (spec 010): on a phone through the list of the groups, on larger
    /// screens through the list beside the group that opens first.
    /// </summary>
    protected static async Task OpenSettingsGroupAsync(IPage page, string title)
    {
        await page.GetByRole(AriaRole.Banner).GetByRole(AriaRole.Link, new() { Name = "Settings", Exact = true }).ClickAsync();
        await page.GetByRole(AriaRole.Link, new() { NameRegex = new Regex($"^{Regex.Escape(title)}") }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(title);
    }

    /// <summary>The taste in the settings after a sign-in whose session has ended since, which the page does not know yet.</summary>
    protected async Task<IPage> OpenSettingsOfEndedSessionAsync(string engine)
    {
        Expected.Add("401");
        App.WithFormsSignIn();
        var context = await NewContextAsync(engine, Screens.Named(Screens.Laptop).Options(engine));
        var page = await context.NewPageAsync();
        var hasReadAgain = WatchReadingAgain(context, "/taste/description");
        await page.GotoAsync("/settings/system");
        await SignInAsync(page);
        await Expect(Description(page)).ToBeVisibleAsync();
        await hasReadAgain();
        await context.ClearCookiesAsync();
        return page;
    }

    /// <summary>
    /// For a page that is opened after this. When it is connected, it reads everything again, and later it asks for nothing by itself. What is
    /// returned waits until it has done so with what has this in its address.
    /// </summary>
    protected static Func<Task> WatchReadingAgain(IBrowserContext context, string what)
    {
        bool isConnected = false, hasReadAgain = false;
        IRequest? again = null;
        context.Request += (_, request) => again = isConnected && request.Url.Contains(what, StringComparison.Ordinal) ? request : again;
        context.Response += (_, response) =>
        {
            isConnected |= response.Url.EndsWith("/api/v1/events", StringComparison.Ordinal);
            hasReadAgain |= response.Request == again;
        };
        return () => UntilAsync(() => Task.FromResult(hasReadAgain), "the page had read everything again after connecting");
    }

    /// <summary>Says to the page what Chromium says when Winnow can be installed. Whether the page keeps the browser from offering that.</summary>
    protected static Task<bool> OfferInstallingAsync(IPage page, string outcome = "accepted") => page.EvaluateAsync<bool>(
        """
        outcome => {
          const offer = new Event('beforeinstallprompt', { cancelable: true })
          offer.prompt = async () => { window.prompted = (window.prompted ?? 0) + 1 }
          offer.userChoice = Promise.resolve({ outcome })
          dispatchEvent(offer)
          return offer.defaultPrevented
        }
        """,
        outcome);

    /// <summary>The question before leaving something that is not saved.</summary>
    protected static ILocator LeaveQuestion(IPage page) => page.GetByRole(AriaRole.Dialog, new() { Name = "Leave without saving?" });

    /// <summary>Playwright cannot hide a page, so the page is told that it is hidden or shown.</summary>
    protected static Task TurnAsync(IPage page, bool hidden) => page.EvaluateAsync(
        """
        hidden => {
          Object.defineProperty(document, 'visibilityState', { configurable: true, get: () => hidden ? 'hidden' : 'visible' })
          document.dispatchEvent(new Event('visibilitychange'))
        }
        """,
        hidden);

    protected static Task UntilAsync(Func<Task<bool>> condition, string what) => UntilAsync(condition, () => what);

    /// <param name="what">Asked for when it took too long, so it can say what was seen last.</param>
    protected static async Task UntilAsync(Func<Task<bool>> condition, Func<string> what)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(15);
        while (!await condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "It took too long until " + what());
            await Task.Delay(25, Ct);
        }
    }

    /// <summary>The place for polite messages. It is there from the start, or else screen readers would not follow it.</summary>
    protected static ILocator Messages(IPage page) => page.Locator("[role=status].visually-hidden");

    /// <summary>How far something is below the edge of what it scrolls in.</summary>
    protected static Task<double> OffsetAsync(ILocator block) => block.EvaluateAsync<double>(
        """
        block => {
          const isPage = document.documentElement.dataset.layout === 'phone'
          const edge = isPage ? document.querySelector('.bar').getBoundingClientRect().bottom : block.closest('[data-scrolls]').getBoundingClientRect().top
          return block.getBoundingClientRect().top - edge
        }
        """);

    /// <summary>
    /// Scrolls as the owner would, so that something is this far below the edge, and rests there. A row gets its real height some frames after
    /// it came near the screen, and what is below it moves then. So one look at the place is not enough.
    /// </summary>
    protected static async Task ReadAsync(ILocator block, double offset)
    {
        await Expect(block).ToBeAttachedAsync();
        await UntilAsync(
            async () =>
            {
                await block.EvaluateAsync(
                    "(block, by) => (document.documentElement.dataset.layout === 'phone' ? document.scrollingElement : block.closest('[data-scrolls]')).scrollBy(0, by)",
                    await OffsetAsync(block) - offset);
                await block.EvaluateAsync(
                    "async () => { for (let i = 0; i < 10; i++) await new Promise(done => requestAnimationFrame(done)) }");
                return Math.Abs(await OffsetAsync(block) - offset) < 1;
            },
            "the block rested at its place");
    }

    protected static async Task StaysAsync(ILocator block, double offset)
    {
        var now = double.NaN;
        await UntilAsync(
            async () => Math.Abs((now = await OffsetAsync(block)) - offset) < 2,
            () => string.Create(CultureInfo.InvariantCulture, $"it was {offset} px below the edge again, instead of {now:F1} px"));
    }

    /// <summary>Winnow tries again by itself after 30 and 60 seconds of the app's clock, which is moved on instead of waiting.</summary>
    protected Task FailForGoodAsync(string id) => UntilAsync(
        async () =>
        {
            App.Time.Advance(TimeSpan.FromMinutes(2));
            return (await Api.GetItemAsync(id, Ct)).Status == "failed";
        },
        "the item failed");

    /// <summary>Captions as the fakes give them: a line every ten seconds.</summary>
    protected static CaptionResult Captions(string title = "A clip", int lines = 60) => CaptionResult.Success(new CaptionContent(
        new VideoDetails(title, "A channel", "https://www.youtube.com/@channel", lines * 10, null, null),
        "en",
        TranscriptKind.Human,
        [.. Enumerable.Range(0, lines).Select(i => new TranscriptSegment(i * 10, 10, $"this is spoken sentence number {i} about the topic at hand"))]));

    protected static GistOutput GistOutput(string tldr = "A gist.") =>
        new(tldr, [new("Point one", 0, null), new("Point two", 200, null), new("Point three", 400, null)], "Anyone.", []);

    /// <summary>The shape of YouTube's picture for a video: 480 x 360.</summary>
    private const string Picture = """<svg xmlns="http://www.w3.org/2000/svg" width="480" height="360"><rect width="480" height="360" fill="#888"/></svg>""";

    public virtual async ValueTask DisposeAsync()
    {
        foreach (var context in _contexts)
        {
            await context.DisposeAsync();
        }

        _host?.Return();
        _api?.Dispose();
        await App.DisposeAsync();
        GC.SuppressFinalize(this);
        var faults = _faults.Where(f => !Expected.Any(e => f.Contains(e, StringComparison.Ordinal))).ToList();
        Assert.True(faults.Count == 0, string.Join('\n', faults));
    }
}
