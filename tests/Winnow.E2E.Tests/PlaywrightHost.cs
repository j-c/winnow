using Microsoft.Playwright;

namespace Winnow.E2E.Tests;

/// <summary>
/// Starts Playwright's Chromium for a test class, or skips the test when none is installed
/// (<c>dotnet build</c>, then <c>pwsh bin/Debug/net10.0/playwright.ps1 install chromium</c>). A failed start is remembered,
/// so the remaining tests skip at once instead of each waiting for the timeout.
/// </summary>
public sealed class PlaywrightHost : IAsyncDisposable
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(30);
    private static string? unavailable;
    private IPlaywright? _playwright;

    public IBrowser Browser { get; private set; } = null!;

    public static async Task<PlaywrightHost> StartAsync()
    {
        Assert.SkipWhen(unavailable is not null, unavailable ?? string.Empty);
        var host = new PlaywrightHost();
        try
        {
            host._playwright = await Playwright.CreateAsync().WaitAsync(StartupTimeout);
            host.Browser = await host._playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true }).WaitAsync(StartupTimeout);
        }
        catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
        {
            unavailable = "Playwright's Chromium is not available: " + ex.Message.Split('\n')[0];
            Assert.Skip(unavailable);
        }

        return host;
    }

    public async Task<IPage> NewPhonePageAsync()
    {
        var context = await Browser.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = new ViewportSize { Width = 360, Height = 740 },
            IsMobile = true,
            HasTouch = true,
        });
        return await context.NewPageAsync();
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
