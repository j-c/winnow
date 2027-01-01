using System.Collections.Concurrent;
using Microsoft.Playwright;

namespace Winnow.E2E.Tests;

/// <summary>
/// Starts a browser for a test, or skips the test when that engine is not installed
/// (<c>dotnet build</c>, then <c>pwsh bin/Debug/net10.0/playwright.ps1 install chromium firefox webkit</c>). A failed start is
/// remembered, so the remaining tests skip at once instead of each waiting for the timeout.
/// </summary>
public sealed class PlaywrightHost : IAsyncDisposable
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(30);
    private static readonly ConcurrentDictionary<string, string> Unavailable = new(StringComparer.Ordinal);
    private IPlaywright? _playwright;

    /// <summary>Lazy, because tests that begin at the same moment would each start a browser, and only one of those would be used.</summary>
    private static readonly ConcurrentDictionary<string, Lazy<Task<PlaywrightHost>>> Shared = new(StringComparer.Ordinal);
    private static readonly ConcurrentQueue<PlaywrightHost> Returned = new();

    public IBrowser Browser { get; private set; } = null!;

    /// <summary>
    /// A browser for one test, which uses contexts of its own and returns it at the end. It ends with the test run. All tests in Chromium
    /// share one, and all in WebKit. In Firefox no two tests have the same one at a time: a single process does most of the work for all
    /// its pages, which becomes slower and slower, and a page fills the screen only while no other test opens a window.
    /// </summary>
    public static async Task<PlaywrightHost> BorrowAsync(string engine) =>
        engine != Browsers.Firefox ? await Shared.GetOrAdd(engine, e => new(() => StartAsync(e))).Value
        : Returned.TryDequeue(out var free) ? free
        : await StartAsync(engine);

    public void Return()
    {
        if (Browser.BrowserType.Name == Browsers.Firefox)
        {
            Returned.Enqueue(this);
        }
    }

    public static async Task<PlaywrightHost> StartAsync(string engine = Browsers.Chromium)
    {
        Assert.SkipWhen(Unavailable.TryGetValue(engine, out var reason), reason ?? string.Empty);
        var host = new PlaywrightHost();
        try
        {
            host._playwright = await Playwright.CreateAsync().WaitAsync(StartupTimeout);
            host.Browser = await host._playwright[engine].LaunchAsync(new BrowserTypeLaunchOptions { Headless = true }).WaitAsync(StartupTimeout);
        }
        catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
        {
            await host.DisposeAsync();
            reason = $"Playwright's {engine} is not available: {ex.Message.Split('\n')[0]}";
            Unavailable[engine] = reason;
            Assert.Skip(reason);
        }

        return host;
    }

    public async ValueTask DisposeAsync()
    {
        if (Browser is not null)
        {
            await Browser.DisposeAsync();
        }

        _playwright?.Dispose();
    }
}
