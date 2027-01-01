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

    public IBrowser Browser { get; private set; } = null!;

    /// <summary>One browser of each engine for all tests, which use a context of their own. It ends with the test run.</summary>
    public static async Task<IBrowser> SharedAsync(string engine) => (await Shared.GetOrAdd(engine, e => new(() => StartAsync(e))).Value).Browser;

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
