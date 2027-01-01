using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Playwright;
using Winnow.TestSupport;

namespace Winnow.E2E.Tests.Adding;

/// <summary>
/// The browser button in Chromium, against the real app. No test tool can press "Allow" in the browser's question, open its right-click menu or
/// press the button. So the browser gets a copy of the button that may already talk to the test's Winnow, and the button is told of a
/// press in the way that the browser does it. What a real press needs is tried by hand (quickstart §3).
/// </summary>
public abstract class ButtonTest : AddingTest
{
    /// <summary>The page of <see cref="AddingTest.Video"/>, as YouTube has it.</summary>
    protected const string VideoPage = Link;

    protected const string OtherPage = "https://www.youtube.com/feed/subscriptions";

    private static readonly string Source = Path.Combine(RepoPaths.Root, "ui", "extension");
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "winnow-button-" + Guid.NewGuid().ToString("N"));
    private IPlaywright? _playwright;
    private Inspected? _background;

    protected ButtonTest()
    {
        App.WatchOrigins("/api/v1/session"); // the button asks for this before anything else
    }

    protected IBrowserContext Browser { get; private set; } = null!;

    /// <summary>How often the button has asked Winnow for anything.</summary>
    protected int Asked => App.Origins.Count;

    /// <param name="address">Where the button looks for Winnow. Null: nobody has told it yet.</param>
    /// <param name="source">Where the files of the button are. Null: in the repository.</param>
    /// <param name="from">The Winnow that the button was downloaded from. Null: what the files say.</param>
    /// <param name="blocksOthers">Whether the owner has told the browser to block the cookies of other sites.</param>
    protected async Task StartBrowserAsync(string? address, ColorScheme scheme = ColorScheme.Light, string? source = null, string? from = null, bool blocksOthers = false)
    {
        StartApp();
        if (blocksOthers)
        {
            var settings = Directory.CreateDirectory(Path.Combine(_folder, "profile", "Default"));
            await File.WriteAllTextAsync(Path.Combine(settings.FullName, "Preferences"), """{"profile":{"cookie_controls_mode":1,"block_third_party_cookies":true}}""", Ct);
        }

        await LaunchAsync(source ?? Source, "button", scheme, from);
        if (address is not null)
        {
            await LookForWinnowAtAsync(address);
        }
    }

    /// <summary>Starts the browser again with the button in another folder, as after an update that was unpacked there.</summary>
    protected async Task RestartFromOtherFolderAsync(string? from = null)
    {
        _background!.Dispose();
        await Browser.CloseAsync();
        File.Delete(Path.Combine(_folder, "profile", "DevToolsActivePort")); // it has the old port
        _playwright!.Dispose();
        await LaunchAsync(Source, "newer button", ColorScheme.Light, from);
    }

    private async Task LaunchAsync(string source, string folder, ColorScheme scheme, string? from)
    {
        var copy = Path.Combine(_folder, folder);
        Directory.CreateDirectory(copy);
        foreach (var file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(copy, Path.GetFileName(file)));
        }

        if (from is not null)
        {
            await File.WriteAllTextAsync(Path.Combine(copy, "home.json"), JsonSerializer.Serialize(new { address = from }), Ct);
        }

        var manifest = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(copy, "manifest.json"), Ct))!;
        manifest["host_permissions"] = new JsonArray("http://127.0.0.1/*", "http://localhost/*", "https://www.youtube.com/*"); // the last for the address of the open page
        await File.WriteAllTextAsync(Path.Combine(copy, "manifest.json"), manifest.ToJsonString(), Ct);

        _playwright = await Playwright.CreateAsync();
        Browser = await _playwright.Chromium.LaunchPersistentContextAsync(Path.Combine(_folder, "profile"), new()
        {
            Channel = "chromium", // the headless shell cannot load extensions
            Headless = true,
            ColorScheme = scheme,
            ViewportSize = new() { Width = 1000, Height = 700 },
            Args =
            [
                $"--disable-extensions-except={copy}",
                $"--load-extension={copy}",
                "--remote-debugging-port=0",
                "--proxy-server=http://127.0.0.1:9", // nobody is there, so nothing gets out. What is on this computer is asked for without it
            ],
        });
        Browser.SetDefaultTimeout(15_000);
        var page = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Adding", "stand-in.html"), Ct);
        await Browser.RouteAsync("https://www.youtube.com/**", route => route.FulfillAsync(new() { ContentType = "text/html", Body = page }));
        await StartedAsync();
    }

    /// <summary>Waits until the background script runs.</summary>
    protected async Task StartedAsync()
    {
        _background = await Inspected.ConnectAsync(Path.Combine(_folder, "profile"), "background.js", Ct);
        await UntilAsync(async () => (await InButtonAsync("typeof chrome === 'object' && !!chrome.action")).GetBoolean(), "the button had started");
    }

    /// <summary>The browser stops the background script after half a minute with nothing to do, and starts it again when it is needed.</summary>
    protected async Task StopAsync()
    {
        await _background!.StopAsync(Ct);
        await UntilAsync(() => _background.IsClosedAsync(Ct), "the background script had stopped");
    }

    /// <summary>Gives the button the address of Winnow, as its set-up page does.</summary>
    protected Task LookForWinnowAtAsync(string address) => InButtonAsync($"chrome.storage.local.set({{ address: {JsonSerializer.Serialize(address)} }})");

    /// <summary>Runs something in the background script of the button.</summary>
    protected Task<JsonElement> InButtonAsync(string expression) => _background!.RunAsync(expression, Ct);

    protected async Task<IPage> VisitAsync(string address)
    {
        var page = Browser.Pages[0];
        await page.GotoAsync(address);
        await page.BringToFrontAsync();
        return page;
    }

    /// <summary>"Add to Winnow" in the right-click menu of a link. Gives the small window, which opens by itself.</summary>
    protected async Task<Inspected> ChooseAsync(string link)
    {
        await InButtonAsync($"void chrome.contextMenus.onClicked.dispatch({{ menuItemId: 'add', linkUrl: {JsonSerializer.Serialize(link)} }}, {{}})");
        return await SmallWindowAsync();
    }

    /// <summary>A press on the button in the toolbar.</summary>
    protected async Task<Inspected> PressAsync()
    {
        await InButtonAsync("chrome.action.openPopup()");
        return await SmallWindowAsync();
    }

    protected Task<Inspected> SmallWindowAsync() => Inspected.ConnectAsync(Path.Combine(_folder, "profile"), "popup.html", Ct);

    /// <summary>Waits until the small window says this and offers these buttons, of which the first has the focus.</summary>
    protected static async Task ExpectAsync(Inspected window, string words, params string[] buttons)
    {
        const string Look = """
            JSON.stringify([
              document.querySelector('[role=status]')?.textContent,
              ...[...document.querySelectorAll('button')].filter(b => b.checkVisibility()).map(b => (b === document.activeElement ? '> ' : '') + b.textContent),
            ])
            """;
        var expected = JsonSerializer.Serialize(new[] { words }.Concat(buttons.Select((b, i) => (i == 0 ? "> " : string.Empty) + b)), Plain);
        var seen = string.Empty;
        await UntilAsync(async () => (seen = (await window.RunAsync(Look, Ct)).GetString()!) == expected, () => $"the small window had {expected}. It has {seen}");
    }

    private static readonly JsonSerializerOptions Plain = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Presses a button of the small window.</summary>
    protected static async Task PressAsync(Inspected window, string name) =>
        await window.RunAsync($"void [...document.querySelectorAll('button')].find(b => b.textContent === {JsonSerializer.Serialize(name)}).click()", Ct);

    /// <summary>The page that a button of the small window opens in a new tab. The small window is gone then.</summary>
    protected async Task<IPage> OpenFromAsync(Inspected window, string name)
    {
        var page = await Browser.RunAndWaitForPageAsync(() => PressAsync(window, name));
        await UntilAsync(() => window.IsClosedAsync(Ct), "the small window had closed");
        return page;
    }

    /// <summary>Closes the small window, as a press anywhere else does.</summary>
    protected static async Task LeaveAsync(Inspected window)
    {
        await window.RunAsync("void setTimeout(() => window.close())", Ct);
        await UntilAsync(() => window.IsClosedAsync(Ct), "the small window had closed");
        window.Dispose();
    }

    /// <summary>A page of the button in a tab, where it can be looked at like any other.</summary>
    protected async Task<IPage> OpenOwnAsync(string file)
    {
        var page = await Browser.NewPageAsync();
        await page.GotoAsync($"chrome-extension://{(await InButtonAsync("chrome.runtime.id")).GetString()}/{file}");
        return page;
    }

    protected static ILocator Entered(IPage page) => page.GetByLabel("The address of your Winnow");

    /// <param name="agrees">What the owner says to the browser's question.</param>
    protected async Task<IPage> OpenSetUpAsync(bool agrees = true)
    {
        var page = await OpenOwnAsync("setup.html");
        await page.EvaluateAsync(
            """
            agrees => {
              window.asked = []
              window.givenBack = []
              chrome.permissions.request = async ({ origins }) => { asked.push(...origins); return agrees }
              chrome.permissions.remove = async ({ origins }) => { givenBack.push(...origins); return true }
            }
            """,
            agrees);
        return page;
    }

    protected async Task<string?> SignAsync() => (await InButtonAsync("chrome.action.getBadgeText({})")).GetString();

    public override async ValueTask DisposeAsync()
    {
        if (Browser is not null)
        {
            await Browser.CloseAsync();
        }

        _background?.Dispose();
        _playwright?.Dispose();
        await base.DisposeAsync();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}
